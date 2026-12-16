using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SharedKernel.Testing;
using SharedKernel.Idempotency;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Fakes;
using SharedKernel.Testing.Logging;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[Trait(TestTraitNames.HostName, TestTraitValues.TestServerHost)]
public sealed class DocumentPrivacySafeguardTests
{
    [Fact]
    public async Task Authorization_cases_cover_every_mapped_document_route_and_policy()
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create();
        using var client = factory.CreateClient();
        var expected = DocumentEndpointRouteCase.All
            .Select(route => (route.Method, route.Pattern))
            .OrderBy(route => route.Pattern, StringComparer.Ordinal)
            .ThenBy(route => route.Method, StringComparer.Ordinal)
            .ToArray();

        // Act
        var endpoints = AdminApiTestHost.ReadRoutes(factory)
            .Where(endpoint => endpoint.RoutePattern.RawText?
                .TrimStart('/')
                .StartsWith("api/v1/documents", StringComparison.Ordinal) is true)
            .ToArray();
        var actual = endpoints
            .SelectMany(endpoint => endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods
                .Select(method => (method, endpoint.RoutePattern.RawText?.TrimStart('/') ?? string.Empty))
                ?? [])
            .OrderBy(route => route.Item2, StringComparer.Ordinal)
            .ThenBy(route => route.method, StringComparer.Ordinal)
            .ToArray();

        // Assert
        actual.ShouldBe(expected);
        foreach (var endpoint in endpoints)
        {
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()
                .Select(metadata => metadata.Policy)
                .ShouldContain(DocumentEndpointRouteCase.ExpectedPolicy(endpoint.RoutePattern.RawText));
        }
    }

    [Fact]
    public async Task Authorization_failures_do_not_execute_audits_or_expose_request_and_token_markers()
    {
        // Arrange
        const string bodyMarker = "SYNTHETIC_RAW_DOCUMENT_REQUEST_7F31";
        const string tokenMarker = "SYNTHETIC_BEARER_TOKEN_8A42";
        var auditStore = new CapturingDocumentAuditStore();
        var unitOfWork = new FakeUnitOfWork();
        using var loggerProvider = new RecordingLoggerProvider();
        await using var factory = AdminApiTestHost.Create(services =>
        {
            services.RemoveAll<IDocumentAuditStore>();
            services.AddSingleton<IDocumentAuditStore>(auditStore);
            services.RemoveAll<IUnitOfWork>();
            services.AddSingleton<IUnitOfWork>(unitOfWork);
            services.AddLogging(logging => logging.AddProvider(loggerProvider));
        });
        using var anonymousClient = factory.CreateClient();
        using var guestClient = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(guestClient, "Guest");
        using var invalidTokenClient = factory.CreateClient();
        invalidTokenClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenMarker);
        using var telemetryCapture = AdminApiTestHost.RecordDocumentTraces(factory);
        using var parentActivity = telemetryCapture.StartParent();

        // Act
        foreach (var (Method, Pattern, RequestPath) in DocumentEndpointRouteCase.All)
        {
            using var anonymousRequest = new HttpRequestMessage(new HttpMethod(Method), new Uri(RequestPath, UriKind.Relative));
            anonymousRequest.Headers.TryAddWithoutValidation("X-Synthetic-Authorization-Marker", tokenMarker);
            if (string.Equals(Method, HttpMethod.Patch.Method, StringComparison.Ordinal))
            {
                anonymousRequest.Content = new StringContent($$"""{"value":"{{bodyMarker}}"}""", Encoding.UTF8, "application/json");
            }

            using var anonymousResponse = await anonymousClient.SendAsync(anonymousRequest, TestContext.Current.CancellationToken);
            var anonymousBody = await anonymousResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            anonymousResponse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            DocumentNoStoreHeaders.ArePresent(anonymousResponse).ShouldBeTrue();
            anonymousBody.ShouldNotContain(bodyMarker, StringComparison.Ordinal);
            anonymousBody.ShouldNotContain(tokenMarker, StringComparison.Ordinal);

            using var guestRequest = new HttpRequestMessage(new HttpMethod(Method), new Uri(RequestPath, UriKind.Relative));
            guestRequest.Headers.TryAddWithoutValidation("X-Synthetic-Authorization-Marker", tokenMarker);
            if (string.Equals(Method, HttpMethod.Patch.Method, StringComparison.Ordinal))
            {
                guestRequest.Content = new StringContent($$"""{"value":"{{bodyMarker}}"}""", Encoding.UTF8, "application/json");
            }

            using var guestResponse = await guestClient.SendAsync(guestRequest, TestContext.Current.CancellationToken);
            var guestBody = await guestResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            guestResponse.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            DocumentNoStoreHeaders.ArePresent(guestResponse).ShouldBeTrue();
            guestBody.ShouldNotContain(bodyMarker, StringComparison.Ordinal);
            guestBody.ShouldNotContain(tokenMarker, StringComparison.Ordinal);
        }

        using var invalidTokenResponse = await invalidTokenClient.GetAsync(
            new Uri(DocumentEndpointRouteCase.All[1].RequestPath, UriKind.Relative),
            TestContext.Current.CancellationToken);

        // Assert
        invalidTokenResponse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        DocumentNoStoreHeaders.ArePresent(invalidTokenResponse).ShouldBeTrue();
        auditStore.Records.ShouldBeEmpty();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
        var logs = DocumentPrivacyLogText.From(loggerProvider);
        logs.ShouldNotContain(bodyMarker, StringComparison.Ordinal);
        logs.ShouldNotContain(tokenMarker, StringComparison.Ordinal);
        var telemetry = telemetryCapture.GetCapturedText(parentActivity.TraceId);
        telemetry.ShouldNotContain(bodyMarker, StringComparison.Ordinal);
        telemetry.ShouldNotContain(tokenMarker, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Authenticated_unmatched_document_path_returns_no_store_headers()
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create();
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");

        // Act
        using var response = await client.GetAsync(
            new Uri("/api/v1/documents/unmatched", UriKind.Relative),
            TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        DocumentNoStoreHeaders.ArePresent(response).ShouldBeTrue();
    }

    [Fact]
    public async Task Document_no_store_scope_does_not_apply_to_a_sibling_path_prefix()
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create();
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");

        // Act
        using var response = await client.GetAsync(
            new Uri("/api/v1/documents-public/unmatched", UriKind.Relative),
            TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        DocumentNoStoreHeaders.ArePresent(response).ShouldBeFalse();
    }

    [Fact]
    public async Task Unsupported_document_method_returns_no_store_headers()
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create();
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var request = new HttpRequestMessage(
            HttpMethod.Delete,
            new Uri($"/api/v1/documents/{Guid.CreateVersion7()}", UriKind.Relative));

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.MethodNotAllowed);
        DocumentNoStoreHeaders.ArePresent(response).ShouldBeTrue();
    }

    [Fact]
    public async Task Rate_limited_document_mutation_returns_no_store_headers()
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create();
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var route = new Uri(
            $"/api/v1/documents/bookings/{Guid.CreateVersion7()}/contract-drafts",
            UriKind.Relative);

        // Act
        for (var requestNumber = 0; requestNumber < 300; requestNumber++)
        {
            using var allowedRequest = new HttpRequestMessage(HttpMethod.Post, route);
            allowedRequest.Headers.TryAddWithoutValidation("Idempotency-Key", "invalid key");
            using var allowedResponse = await client.SendAsync(
                allowedRequest,
                TestContext.Current.CancellationToken);
            allowedResponse.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        using var limitedRequest = new HttpRequestMessage(HttpMethod.Post, route);
        limitedRequest.Headers.TryAddWithoutValidation("Idempotency-Key", "invalid key");
        using var limitedResponse = await client.SendAsync(
            limitedRequest,
            TestContext.Current.CancellationToken);

        // Assert
        limitedResponse.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        DocumentNoStoreHeaders.ArePresent(limitedResponse).ShouldBeTrue();
    }

    [Fact]
    public async Task Disabled_payment_workflow_does_not_record_a_document_operation()
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create(configureConfiguration: configuration => configuration["Payments:Enabled"] = "false");
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var metrics = AdminApiTestHost.RecordMetrics(factory);
        using var traces = AdminApiTestHost.RecordDocumentTraces(factory);

        // Act
        using var response = await client.GetAsync(
            new Uri($"/api/v1/documents/{Guid.CreateVersion7()}/payment-instructions", UriKind.Relative),
            TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        DocumentNoStoreHeaders.ArePresent(response).ShouldBeTrue();
        metrics.MeasurementsOf("admin.document.operation").ShouldBeEmpty();
        traces.DocumentOperations().ShouldBeEmpty();
    }

    [Fact]
    public async Task Unhandled_document_exception_overrides_unsafe_cache_headers_with_no_store()
    {
        // Arrange
        const string failureMarker = "SYNTHETIC_DOCUMENT_STORE_FAILURE_69FE";
        using var loggerProvider = new RecordingLoggerProvider();
        await using var factory = AdminApiTestHost.Create(services =>
        {
            services.Replace(ServiceDescriptor.Scoped<IDocumentStore>(_ =>
                new ThrowingDocumentStore(new InvalidOperationException(failureMarker))));
            services.AddLogging(logging => logging.AddProvider(loggerProvider));
            services.Configure<ProblemDetailsOptions>(options =>
            {
                options.CustomizeProblemDetails = context =>
                {
                    context.HttpContext.Response.Headers.CacheControl = "public, max-age=3600";
                };
            });
        }, environment: Environments.Production);
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var metrics = AdminApiTestHost.RecordMetrics(factory);
        using var traces = AdminApiTestHost.RecordDocumentTraces(factory);

        // Act
        using var response = await client.GetAsync(
            new Uri($"/api/v1/documents/{Guid.CreateVersion7()}/download", UriKind.Relative),
            TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        DocumentNoStoreHeaders.ArePresent(response).ShouldBeTrue();
        var (_, count, tags) = metrics.MeasurementsOf("admin.document.operation").ShouldHaveSingleItem();
        count.ShouldBe(1L);
        tags.ToArray().ShouldBe(
        [
            new KeyValuePair<string, object?>("document.operation", "download"),
            new KeyValuePair<string, object?>("document.outcome", "failed"),
        ]);
        var operation = traces.DocumentOperations().ShouldHaveSingleItem();
        operation.Events.ShouldBeEmpty();
        operation.Status.ShouldBe(ActivityStatusCode.Error);
        operation.StatusDescription.ShouldBeNull();
        traces.GetCapturedText(operation.TraceId).ShouldNotContain(failureMarker, StringComparison.Ordinal);
        var log = loggerProvider.Records.Where(record => record.EventId.Name == "DocumentOperationCompleted").ShouldHaveSingleItem();
        log.Level.ShouldBe(LogLevel.Error);
        log.Exception.ShouldBeNull();
        log.Message.ShouldNotContain(failureMarker, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Document_error_responses_for_every_route_disable_storage()
    {
        // Arrange
        var missingDocuments = new MissingDocumentServices();
        var auditStore = new CapturingDocumentAuditStore();
        var unitOfWork = new FakeUnitOfWork();
        await using var factory = AdminApiTestHost.Create(services =>
        {
            services.RemoveAll<IIdempotencyStore>();
            services.AddSingleton<IIdempotencyStore, UncompletedDocumentIdempotencyStore>();
            services.RemoveAll<IDocumentStore>();
            services.AddSingleton<IDocumentStore>(missingDocuments);
            services.RemoveAll<IDocumentQueryService>();
            services.AddSingleton<IDocumentQueryService>(missingDocuments);
            services.RemoveAll<IDocumentAuditStore>();
            services.AddSingleton<IDocumentAuditStore>(auditStore);
            services.RemoveAll<IUnitOfWork>();
            services.AddSingleton<IUnitOfWork>(unitOfWork);
            services.RemoveAll<IDocumentHoldQuery>();
            services.AddSingleton<IDocumentHoldQuery>(new FakeDocumentHoldQuery(new InMemoryDispositionHoldStore()));
        });
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var outcomes = new List<(string Pattern, HttpStatusCode StatusCode, bool HasNoStoreHeaders)>();

        // Act
        foreach (var (Method, Pattern, RequestPath) in DocumentEndpointRouteCase.All)
        {
            using var request = new HttpRequestMessage(
                new HttpMethod(Method),
                new Uri(RequestPath, UriKind.Relative));
            if (Pattern.Contains("bookings/{bookingId:guid}", StringComparison.Ordinal) || Pattern.Contains("tours/{tourId:guid}", StringComparison.Ordinal))
            {
                request.Headers.TryAddWithoutValidation("Idempotency-Key", "invalid key");
            }
            else if (Pattern.EndsWith("/regenerate", StringComparison.Ordinal))
            {
                request.Headers.Add("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
            }

            if (string.Equals(Method, HttpMethod.Patch.Method, StringComparison.Ordinal))
            {
                request.Content = new StringContent("{\"value\":\"Updated\"}", Encoding.UTF8, "application/json");
            }

            if (Pattern.Contains("/holds", StringComparison.Ordinal) && string.Equals(Method, HttpMethod.Post.Method, StringComparison.Ordinal))
            {
                request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
            }

            using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
            outcomes.Add((Pattern, response.StatusCode, DocumentNoStoreHeaders.ArePresent(response)));
        }

        // Assert
        outcomes.Count.ShouldBe(DocumentEndpointRouteCase.All.Count);
        outcomes.ShouldHaveSingleItem(outcome => outcome.Pattern.EndsWith("/contract-drafts", StringComparison.Ordinal))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        outcomes.Where(outcome => outcome.Pattern.EndsWith("/partner-briefings", StringComparison.Ordinal) || outcome.Pattern.EndsWith("/presentations", StringComparison.Ordinal))
            .Select(outcome => outcome.StatusCode).ShouldBe([HttpStatusCode.BadRequest, HttpStatusCode.BadRequest]);
        outcomes.Where(outcome => !outcome.Pattern.Contains("bookings/{bookingId:guid}", StringComparison.Ordinal) && !outcome.Pattern.Contains("tours/{tourId:guid}", StringComparison.Ordinal) && !outcome.Pattern.Contains("payment-instructions", StringComparison.Ordinal) && !outcome.Pattern.Contains("/holds", StringComparison.Ordinal))
            .All(outcome => outcome.StatusCode == HttpStatusCode.NotFound)
            .ShouldBeTrue();
        foreach (var (Pattern, StatusCode, HasNoStoreHeaders) in outcomes.Where(outcome => outcome.Pattern.Contains("payment-instructions", StringComparison.Ordinal)))
        {
            var assertionTarget1 = StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.NotFound or HttpStatusCode.UnsupportedMediaType;
            assertionTarget1
                .ShouldBeTrue($"Unexpected status for {Pattern}: {StatusCode}.");
        }
        outcomes.Where(outcome => outcome.Pattern.Contains("/holds", StringComparison.Ordinal) && !outcome.Pattern.EndsWith("documents/holds", StringComparison.Ordinal))
            .All(outcome => outcome.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest)
            .ShouldBeTrue();
        outcomes.ShouldHaveSingleItem(outcome => outcome.Pattern.EndsWith("documents/holds", StringComparison.Ordinal))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        outcomes.All(outcome => outcome.HasNoStoreHeaders).ShouldBeTrue();
    }

    [Fact]
    public async Task Rejected_document_mutation_logs_and_telemetry_exclude_content_and_request_markers()
    {
        // Arrange
        const string contentMarker = "SYNTHETIC_DOCUMENT_CONTENT_9B53";
        const string requestMarker = "SYNTHETIC_RAW_REQUEST_BODY_A164";
        const string tokenMarker = "SYNTHETIC_AUTHORIZATION_TOKEN_B275";
        var missingDocuments = new MissingDocumentServices();
        using var loggerProvider = new RecordingLoggerProvider();
        await using var factory = AdminApiTestHost.Create(services =>
        {
            services.RemoveAll<IDocumentStore>();
            services.AddSingleton<IDocumentStore>(missingDocuments);
            services.RemoveAll<IDocumentQueryService>();
            services.AddSingleton<IDocumentQueryService>(missingDocuments);
            services.AddLogging(logging => logging.AddProvider(loggerProvider));
        });
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        var documentId = Guid.CreateVersion7();
        using var metrics = AdminApiTestHost.RecordMetrics(factory);
        using var telemetryCapture = AdminApiTestHost.RecordDocumentTraces(factory);
        using var request = new HttpRequestMessage(
            HttpMethod.Patch,
            new Uri($"/api/v1/documents/{documentId}/fields/greeting", UriKind.Relative));
        request.Headers.TryAddWithoutValidation("X-Synthetic-Authorization-Marker", tokenMarker);
        request.Headers.TryAddWithoutValidation("X-Correlation-ID", requestMarker);
        request.Content = new StringContent(
            $$"""
            {
              "value": "{{contentMarker}}",
              "rawRequest": "{{requestMarker}}"
            }
            """,
            Encoding.UTF8,
            "application/json");
        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        var responseBody = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var (_, count, tags) = metrics.MeasurementsOf("admin.document.operation").ShouldHaveSingleItem();
        count.ShouldBe(1L);
        tags.ToArray().ShouldBe(
        [
            new KeyValuePair<string, object?>("document.operation", "update_field"),
            new KeyValuePair<string, object?>("document.outcome", "rejected"),
        ]);
        var operation = telemetryCapture.DocumentOperations().ShouldHaveSingleItem();
        var correlation = operation.GetTagItem("document.correlation") as string;
        Guid.TryParseExact(correlation, "N", out _).ShouldBeTrue();
        var documentTags = operation.TagObjects.Where(tag => tag.Key.StartsWith("document.", StringComparison.Ordinal)).ToArray();
        documentTags.ShouldBe(
        [
            new KeyValuePair<string, object?>("document.operation", "update_field"),
            new KeyValuePair<string, object?>("document.correlation", correlation),
            new KeyValuePair<string, object?>("document.outcome", "rejected"),
        ]);
        var log = loggerProvider.Records.Where(record => record.EventId.Name == "DocumentOperationCompleted").ShouldHaveSingleItem();
        log.Level.ShouldBe(LogLevel.Information);
        log.Exception.ShouldBeNull();
        log.State.Where(pair => pair.Key != "{OriginalFormat}").OrderBy(pair => pair.Key, StringComparer.Ordinal).ToArray().ShouldBe(
        [
            new KeyValuePair<string, object?>("Correlation", correlation),
            new KeyValuePair<string, object?>("Operation", "update_field"),
            new KeyValuePair<string, object?>("Outcome", "rejected"),
        ]);
        foreach (var marker in new[] { contentMarker, requestMarker, tokenMarker })
        {
            responseBody.ShouldNotContain(marker, StringComparison.Ordinal);
            DocumentPrivacyLogText.From(loggerProvider).ShouldNotContain(marker, StringComparison.Ordinal);
            telemetryCapture.GetCapturedText(operation.TraceId).ShouldNotContain(marker, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Preview_rejection_audit_and_telemetry_share_server_generated_correlation()
    {
        // Arrange
        const string requestCorrelation = "SYNTHETIC_UNTRUSTED_CORRELATION_8C4B";
        var auditStore = new CapturingDocumentAuditStore();
        using var loggerProvider = new RecordingLoggerProvider();
        await using var factory = AdminApiTestHost.Create(services =>
        {
            services.Replace(ServiceDescriptor.Scoped<IDocumentQueryService, MissingDocumentServices>());
            services.Replace(ServiceDescriptor.Singleton<IDocumentAuditStore>(auditStore));
            services.Replace(ServiceDescriptor.Singleton<IUnitOfWork>(new FakeUnitOfWork()));
            services.AddLogging(logging => logging.AddProvider(loggerProvider));
        });
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var telemetry = AdminApiTestHost.RecordDocumentTraces(factory);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"/api/v1/documents/{Guid.CreateVersion7()}", UriKind.Relative));
        request.Headers.TryAddWithoutValidation("X-Correlation-ID", requestCorrelation);

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var audit = auditStore.Records.ShouldHaveSingleItem();
        Guid.TryParseExact(audit.CorrelationId, "N", out _).ShouldBeTrue();
        var operation = telemetry.DocumentOperations().ShouldHaveSingleItem();
        operation.GetTagItem("document.operation").ShouldBe("preview");
        operation.GetTagItem("document.correlation").ShouldBe(audit.CorrelationId);
        var log = loggerProvider.Records.Where(record => record.EventId.Name == "DocumentOperationCompleted").ShouldHaveSingleItem();
        log.State.ShouldContain(new KeyValuePair<string, object?>("Correlation", audit.CorrelationId));
    }
}
