using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SharedKernel.BuildingBlocks;
using SharedKernel.Testing;
using SharedKernel.Idempotency;
using ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentEndpointFailureTests
{
    private const string OversizedIdempotencyKey =
        "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa" +
        "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    [Theory]
    [InlineData("generate", null, false)]
    [InlineData("generate", "", false)]
    [InlineData("generate", " ", false)]
    [InlineData("generate", "invalid key", false)]
    [InlineData("generate", OversizedIdempotencyKey, false)]
    [InlineData("generate", "first-key", true)]
    [InlineData("regenerate", null, false)]
    [InlineData("regenerate", "", false)]
    [InlineData("regenerate", " ", false)]
    [InlineData("regenerate", "invalid key", false)]
    [InlineData("regenerate", OversizedIdempotencyKey, false)]
    [InlineData("regenerate", "first-key", true)]
    public async Task Invalid_idempotency_headers_are_rejected_before_document_commands_run(string operation, string? key, bool multipleValues)
    {
        // Arrange
        var resourceId = Guid.CreateVersion7();
        var route = operation switch
        {
            "generate" => $"/api/v1/documents/bookings/{resourceId}/contract-drafts",
            "regenerate" => $"/api/v1/documents/{resourceId}/regenerate",
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "Unsupported document operation.")
        };
        var missingDocuments = new MissingDocumentServices();
        var auditStore = new CapturingDocumentAuditStore();
        var unitOfWork = new FakeUnitOfWork();
        var idempotencyStore = new UnstartedDocumentIdempotencyStore();
        await using var factory = AdminApiTestHost.Create(services =>
        {
            services.RemoveAll<IQueryService>();
            services.AddSingleton<IQueryService, MissingDocumentSourceQueries>();
            services.RemoveAll<IDocumentSourceQuery>();
            services.AddSingleton<IDocumentSourceQuery, MissingDocumentSourceQueries>();
            services.RemoveAll<IIdempotencyStore>();
            services.AddSingleton<IIdempotencyStore>(idempotencyStore);
            services.RemoveAll<IDocumentStore>();
            services.AddSingleton<IDocumentStore>(missingDocuments);
            services.RemoveAll<IDocumentQueryService>();
            services.AddSingleton<IDocumentQueryService>(missingDocuments);
            services.RemoveAll<IDocumentAuditStore>();
            services.AddSingleton<IDocumentAuditStore>(auditStore);
            services.RemoveAll<IUnitOfWork>();
            services.AddSingleton<IUnitOfWork>(unitOfWork);
        });
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(route, UriKind.Relative));
        if (key is not null)
        {
            string[] headerValues = multipleValues ? [key, "second-key"] : [key];
            request.Headers.TryAddWithoutValidation("Idempotency-Key", headerValues).ShouldBeTrue();
        }

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(
            TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        DocumentNoStoreHeaders.ArePresent(response).ShouldBeTrue();
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
        problem.ShouldNotBeNull();
        problem.Status.ShouldBe((int?)HttpStatusCode.BadRequest);
        problem.Errors.ContainsKey("Idempotency-Key").ShouldBeTrue();
        var expectedMessage = string.IsNullOrEmpty(key) ? "Idempotency-Key is required." : "Idempotency-Key is invalid.";
        problem.Errors["Idempotency-Key"].ShouldHaveSingleItem().ShouldBe(expectedMessage);
        idempotencyStore.RequestedOperations.ShouldBeEmpty();
        auditStore.Records.ShouldBeEmpty();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Theory]
    [InlineData("generate")]
    [InlineData("regenerate")]
    public async Task A_valid_padded_idempotency_key_reaches_the_command_with_its_normalized_value(string operation)
    {
        // Arrange
        var resourceId = Guid.CreateVersion7();
        var route = operation == "generate"
            ? $"/api/v1/documents/bookings/{resourceId}/contract-drafts"
            : $"/api/v1/documents/{resourceId}/regenerate";
        var missingDocuments = new MissingDocumentServices();
        var idempotencyStore = new UnstartedDocumentIdempotencyStore();
        await using var factory = AdminApiTestHost.Create(services =>
        {
            services.RemoveAll<IQueryService>();
            services.AddSingleton<IQueryService, MissingDocumentSourceQueries>();
            services.RemoveAll<IDocumentSourceQuery>();
            services.AddSingleton<IDocumentSourceQuery, MissingDocumentSourceQueries>();
            services.RemoveAll<IIdempotencyStore>();
            services.AddSingleton<IIdempotencyStore>(idempotencyStore);
            services.RemoveAll<IDocumentStore>();
            services.AddSingleton<IDocumentStore>(missingDocuments);
            services.RemoveAll<IDocumentQueryService>();
            services.AddSingleton<IDocumentQueryService>(missingDocuments);
        });
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(route, UriKind.Relative));
        request.Headers.TryAddWithoutValidation("Idempotency-Key", "  valid-key  ").ShouldBeTrue();

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        DocumentNoStoreHeaders.ArePresent(response).ShouldBeTrue();
        var requestedOperation = idempotencyStore.RequestedOperations.ShouldHaveSingleItem();
        requestedOperation.Key.ShouldBe(DocumentCommandIdempotency.DigestKey(IdempotencyKey.From("valid-key")));
    }

    [Theory]
    [InlineData("pt-BR", "The tour service contract template is not available in locale 'pt-BR'.")]
    [InlineData("en-US", "The tour service contract template is not available in locale 'en-US'.")]
    [InlineData("", "locale must be a language tag of at most 35 letters, digits, or hyphens.")]
    public async Task Generating_a_contract_draft_in_an_unavailable_locale_returns_validation_and_creates_nothing(
        string locale, string expectedMessage)
    {
        // Arrange
        var bookingId = Guid.CreateVersion7();
        var missingDocuments = new MissingDocumentServices();
        var auditStore = new CapturingDocumentAuditStore();
        var idempotencyStore = new UnstartedDocumentIdempotencyStore();
        var unitOfWork = new FakeUnitOfWork();
        await using var factory = AdminApiTestHost.Create(services =>
        {
            services.RemoveAll<IQueryService>();
            services.AddSingleton<IQueryService, MissingDocumentSourceQueries>();
            services.RemoveAll<IDocumentSourceQuery>();
            services.AddSingleton<IDocumentSourceQuery, MissingDocumentSourceQueries>();
            services.RemoveAll<IIdempotencyStore>();
            services.AddSingleton<IIdempotencyStore>(idempotencyStore);
            services.RemoveAll<IDocumentStore>();
            services.AddSingleton<IDocumentStore>(missingDocuments);
            services.RemoveAll<IDocumentQueryService>();
            services.AddSingleton<IDocumentQueryService>(missingDocuments);
            services.RemoveAll<IDocumentAuditStore>();
            services.AddSingleton<IDocumentAuditStore>(auditStore);
            services.RemoveAll<IUnitOfWork>();
            services.AddSingleton<IUnitOfWork>(unitOfWork);
        });
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            new Uri($"/api/v1/documents/bookings/{bookingId}/contract-drafts?locale={Uri.EscapeDataString(locale)}", UriKind.Relative));
        request.Headers.TryAddWithoutValidation("Idempotency-Key", "locale-key").ShouldBeTrue();

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(
            TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        DocumentNoStoreHeaders.ArePresent(response).ShouldBeTrue();
        problem.ShouldNotBeNull().Errors["locale"].ShouldHaveSingleItem().ShouldBe(expectedMessage);
        idempotencyStore.RequestedOperations.ShouldBeEmpty();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Theory]
    [InlineData("GET", "", DocumentAuditOperation.Read)]
    [InlineData("GET", "/download", DocumentAuditOperation.Download)]
    public async Task Missing_document_operations_return_not_found_and_persist_rejected_audits(
        string method,
        string suffix,
        DocumentAuditOperation expectedOperation)
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        var missingDocuments = new MissingDocumentServices();
        var auditStore = new CapturingDocumentAuditStore();
        var unitOfWork = new FakeUnitOfWork();
        await using var factory = AdminApiTestHost.Create(services =>
        {
            services.RemoveAll<IIdempotencyStore>();
            services.AddSingleton<IIdempotencyStore, UnstartedDocumentIdempotencyStore>();
            services.RemoveAll<IDocumentStore>();
            services.AddSingleton<IDocumentStore>(missingDocuments);
            services.RemoveAll<IDocumentQueryService>();
            services.AddSingleton<IDocumentQueryService>(missingDocuments);
            services.RemoveAll<IDocumentAuditStore>();
            services.AddSingleton<IDocumentAuditStore>(auditStore);
            services.RemoveAll<IUnitOfWork>();
            services.AddSingleton<IUnitOfWork>(unitOfWork);
        });
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var request = new HttpRequestMessage(
            new HttpMethod(method),
            new Uri($"/api/v1/documents/{documentId}{suffix}", UriKind.Relative));
        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
        var audit = auditStore.Records.ShouldHaveSingleItem();
        audit.Operation.ShouldBe(expectedOperation);
        audit.Outcome.ShouldBe(DocumentAuditOutcome.Rejected);
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.DocumentNotFound);
        audit.DocumentId.ShouldBeNull();
        audit.BookingId.ShouldBeNull();
        audit.DocumentRevision.ShouldBeNull();
        audit.ActorId.ShouldBe("test-user");
        string.IsNullOrWhiteSpace(audit.CorrelationId).ShouldBeFalse();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Theory]
    [InlineData("POST", "/review")]
    [InlineData("POST", "/changes-requested")]
    [InlineData("POST", "/changes-acknowledged")]
    [InlineData("PATCH", "/fields/greeting")]
    [InlineData("POST", "/approve")]
    [InlineData("POST", "/finalize")]
    [InlineData("POST", "/void")]
    public async Task Transactional_document_mutations_for_a_missing_document_return_not_found(string method, string suffix)
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create(services =>
        {
            services.RemoveAll<IDocumentStore>();
            services.AddSingleton<IDocumentStore, MissingDocumentServices>();
        });
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var request = new HttpRequestMessage(
            new HttpMethod(method),
            new Uri($"/api/v1/documents/{Guid.CreateVersion7()}{suffix}", UriKind.Relative));
        if (string.Equals(method, "PATCH", StringComparison.Ordinal))
        {
            request.Content = JsonContent.Create(new UpdateDocumentFieldDto { Value = "Updated" });
        }

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
    }

    [Theory]
    [InlineData(
        "/review",
        DocumentAuditOperation.BeginReview,
        nameof(ConcurrencyConflictException),
        "The data was changed or removed by someone else. Reload it and try again.")]
    [InlineData(
        "/regenerate",
        DocumentAuditOperation.Regenerate,
        nameof(ConcurrencyConflictException),
        "The data was changed or removed by someone else. Reload it and try again.")]
    [InlineData(
        "/review",
        DocumentAuditOperation.BeginReview,
        nameof(DocumentRevisionConflictException),
        "A document revision already exists for this booking. Reload and retry.")]
    [InlineData(
        "/regenerate",
        DocumentAuditOperation.Regenerate,
        nameof(DocumentRevisionConflictException),
        "A document revision already exists for this booking. Reload and retry.")]
    [InlineData(
        "/review",
        DocumentAuditOperation.BeginReview,
        nameof(DocumentBookingEligibilityConflictException),
        "A customer-facing document draft requires a confirmed or completed booking.")]
    [InlineData(
        "/regenerate",
        DocumentAuditOperation.Regenerate,
        nameof(DocumentBookingEligibilityConflictException),
        "A customer-facing document draft requires a confirmed or completed booking.")]
    public async Task Document_command_exception_families_return_conflict_with_the_required_audit_behavior(
        string suffix,
        DocumentAuditOperation expectedOperation,
        string exceptionFamily,
        string expectedDetail)
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        Exception exception = exceptionFamily switch
        {
            nameof(ConcurrencyConflictException) => new ConcurrencyConflictException(new InvalidOperationException("The version changed.")),
            nameof(DocumentRevisionConflictException) => new DocumentRevisionConflictException(),
            nameof(DocumentBookingEligibilityConflictException) => new DocumentBookingEligibilityConflictException(),
            _ => throw new ArgumentOutOfRangeException(
                nameof(exceptionFamily),
                exceptionFamily,
                "Unsupported document exception family.")
        };
        var queryService = new MissingDocumentServices();
        var auditStore = new CapturingDocumentAuditStore();
        var unitOfWork = new FakeUnitOfWork();
        await using var factory = AdminApiTestHost.Create(services =>
        {
            services.RemoveAll<IIdempotencyStore>();
            services.AddSingleton<IIdempotencyStore, UnstartedDocumentIdempotencyStore>();
            services.RemoveAll<IDocumentStore>();
            services.AddSingleton<IDocumentStore>(new ThrowingDocumentStore(exception));
            services.RemoveAll<IDocumentQueryService>();
            services.AddSingleton<IDocumentQueryService>(queryService);
            services.RemoveAll<IDocumentAuditStore>();
            services.AddSingleton<IDocumentAuditStore>(auditStore);
            services.RemoveAll<IUnitOfWork>();
            services.AddSingleton<IUnitOfWork>(unitOfWork);
        });
        using var client = factory.CreateClient();
        AdminApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            new Uri($"/api/v1/documents/{documentId}{suffix}", UriKind.Relative));
        if (string.Equals(suffix, "/regenerate", StringComparison.Ordinal))
        {
            request.Headers.Add("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        }

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
        problem.ShouldNotBeNull();
        problem.Status.ShouldBe((int?)HttpStatusCode.Conflict);
        problem.Title.ShouldBe("Conflict");
        problem.Detail.ShouldBe(expectedDetail);

        var audit = auditStore.Records.ShouldHaveSingleItem();
        audit.Operation.ShouldBe(expectedOperation);
        audit.Outcome.ShouldBe(DocumentAuditOutcome.Rejected);
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.DocumentId.ShouldBe(documentId);
        audit.BookingId.ShouldBeNull();
        audit.DocumentRevision.ShouldBeNull();
        audit.ActorId.ShouldBe("test-user");
        string.IsNullOrWhiteSpace(audit.CorrelationId).ShouldBeFalse();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }
}
