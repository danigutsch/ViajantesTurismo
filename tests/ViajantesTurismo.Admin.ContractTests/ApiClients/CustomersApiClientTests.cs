using System.Net;
using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using HttpOutcomeKind = SharedKernel.HttpClients.HttpOutcomeKind;
using CatalogToursApiClientTestsHelpers = SharedKernel.Testing.Contracts.ContractHttpClientTestHelper;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;
using SharedKernel.Testing.Logging;

namespace ViajantesTurismo.Admin.ContractTests.ApiClients;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.ContractCategory)]
public sealed class CustomersApiClientTests
{
    [Fact]
    public void Progress_overload_has_a_default_read_only_memory_implementation()
    {
        // Arrange
        var parameterTypes = new[] { typeof(ReadOnlyMemory<byte>), typeof(string), typeof(IProgress<long>), typeof(CancellationToken) };

        // Act
        var overload = typeof(ICustomersApiClient).GetMethod(nameof(ICustomersApiClient.ImportCustomers), parameterTypes);

        // Assert
        overload.ShouldNotBeNull();
        overload.IsAbstract.ShouldBeFalse();
    }

    [Fact]
    public async Task Reads_the_requested_customer_page_and_total()
    {
        // Arrange
        var requestPath = string.Empty;
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            requestPath = request.RequestUri?.PathAndQuery ?? string.Empty;
            return CatalogToursApiClientTestsHelpers.JsonResponse("""
                {"items":[{"id":"11111111-1111-1111-1111-111111111111","firstName":"Alice","lastName":"Rider",
                           "email":"alice@example.test","mobile":"+15550000001","nationality":"Brazilian"}],"total":27}
                """);
        });
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient);

        // Act
        var outcome = await sut.GetCustomerPage(2, CustomerPageSort.Name, descending: true, TestContext.Current.CancellationToken);

        // Assert
        requestPath.ShouldBe("/api/v1/customers/page?page=2&sort=Name&descending=True");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var page = outcome.Value.ShouldNotBeNull();
        page.Total.ShouldBe(27);
        page.Items.ShouldHaveSingleItem().FirstName.ShouldBe("Alice");
    }

    [Fact]
    public async Task Customer_page_rejects_an_oversized_response()
    {
        // Arrange
        const int oversizedResponseLength = 2 * 1024 * 1024;
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ =>
            CatalogToursApiClientTestsHelpers.JsonResponse($"{{\"items\":[{{\"firstName\":\"{new string('x', oversizedResponseLength)}\"}}],\"total\":1}}"));
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient);

        // Act
        var outcome = await sut.GetCustomerPage(1, CustomerPageSort.Name, descending: false, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
        outcome.StatusCode.ShouldBe(HttpStatusCode.OK);
        outcome.Value.ShouldBeNull();
    }

    [Fact]
    public async Task Conflict_lookup_sends_email_keys_only_in_the_JSON_body_and_keeps_match_order()
    {
        // Arrange
        const string email = "existing@example.test";
        const string missingEmail = "file-only@example.test";
        var id = Guid.CreateVersion7();
        string[]? body = null;
        string? path = null;
        HttpMethod? method = null;
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(async (request, ct) =>
        {
            path = request.RequestUri?.PathAndQuery;
            method = request.Method;
            body = await request.Content.ShouldNotBeNull().ReadFromJsonAsync<string[]>(ct);
            return CatalogToursApiClientTestsHelpers.JsonResponse($"[null,\"{id}\"]");
        });
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient);

        // Act
        var outcome = await sut.FindCustomerImportConflictIds([missingEmail, email], TestContext.Current.CancellationToken);

        // Assert
        method.ShouldBe(HttpMethod.Post);
        path.ShouldBe("/api/v1/customers/import/conflicts/lookup");
        body.ShouldNotBeNull().ShouldBe([missingEmail, email]);
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        outcome.Value.ShouldNotBeNull().ShouldBe([null, id]);
    }

    [Fact]
    public async Task GetCustomerById_returns_null_when_not_found()
    {
        // Arrange
        var customerId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var requestPath = string.Empty;
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            requestPath = request.RequestUri?.AbsolutePath ?? string.Empty;
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient);

        // Act
        var outcome = await sut.GetCustomerById(customerId, TestContext.Current.CancellationToken);

        // Assert
        requestPath.ShouldBe($"/api/v1/customers/{customerId}");
        outcome.Kind.ShouldBe(HttpOutcomeKind.NotFound);
        outcome.Value.ShouldBeNull();
    }

    [Fact]
    public async Task GetCustomerById_returns_malformed_outcome_when_admin_API_returns_success_with_null_body()
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => CatalogToursApiClientTestsHelpers.JsonResponse("null"));
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient);

        // Act
        var outcome = await sut.GetCustomerById(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
        outcome.Value.ShouldBeNull();
    }

    [Fact]
    public async Task CreateCustomer_returns_location_header()
    {
        // Arrange
        var requestPath = string.Empty;
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            requestPath = request.RequestUri?.AbsolutePath ?? string.Empty;
            return new HttpResponseMessage(HttpStatusCode.Created)
            {
                Headers = { Location = new Uri("https://management.example/customers/created", UriKind.Absolute) }
            };
        });
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient);

        // Act
        var outcome = await sut.CreateCustomer(BuildCreateCustomerDto(), TestContext.Current.CancellationToken);

        // Assert
        requestPath.ShouldBe("/api/v1/customers");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        outcome.StatusCode.ShouldBe(HttpStatusCode.Created);
        outcome.Location.ShouldBe(new Uri("https://management.example/customers/created", UriKind.Absolute));
    }

    [Fact]
    public async Task CreateCustomer_returns_success_when_location_header_is_absent()
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => new HttpResponseMessage(HttpStatusCode.Created));
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient);

        // Act
        var outcome = await sut.CreateCustomer(BuildCreateCustomerDto(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        outcome.StatusCode.ShouldBe(HttpStatusCode.Created);
        outcome.Location.ShouldBeNull();
    }

    [Fact]
    public async Task CreateCustomer_returns_validation_problem_for_validation_errors()
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ =>
            CatalogToursApiClientTestsHelpers.JsonResponse(
                """
                {
                  "type":"https://tools.ietf.org/html/rfc9110#section-15.5.1",
                  "title":"One or more validation errors occurred.",
                  "status":400,
                  "errors":{"Email":["The Email field is not a valid e-mail address."]}
                }
                """,
                HttpStatusCode.BadRequest));
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient);

        // Act
        var outcome = await sut.CreateCustomer(BuildCreateCustomerDto(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.ValidationProblem);
        outcome.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        outcome.ValidationErrors.ShouldNotBeNull();
        outcome.ValidationErrors.ContainsKey("Email").ShouldBeTrue();
        outcome.ValidationErrors["Email"][0].ShouldContain("not a valid e-mail address", StringComparison.Ordinal);
    }

    [Fact]
    public async Task CreateCustomer_returns_empty_body_for_empty_validation_problem()
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => new HttpResponseMessage(HttpStatusCode.BadRequest));
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient);

        // Act
        var outcome = await sut.CreateCustomer(BuildCreateCustomerDto(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.EmptyBody);
        outcome.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{ \"errors\": {} }")]
    public async Task CreateCustomer_returns_malformed_body_for_invalid_validation_problem(string content)
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ =>
            CatalogToursApiClientTestsHelpers.JsonResponse(content, HttpStatusCode.BadRequest));
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient);

        // Act
        var outcome = await sut.CreateCustomer(BuildCreateCustomerDto(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
        outcome.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateCustomer_logs_malformed_validation_problem_without_response_body()
    {
        // Arrange
        var logger = new RecordingLogger<CustomersApiClient>();
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ =>
            CatalogToursApiClientTestsHelpers.JsonResponse("not json alice@example.test", HttpStatusCode.BadRequest));
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient, logger);

        // Act
        var outcome = await sut.CreateCustomer(BuildCreateCustomerDto(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
        var entry = logger.Records.ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Warning);
        entry.EventId.Id.ShouldBe(1);
        entry.Message.ShouldBe("Customer create returned BadRequest with outcome MalformedBody.");
        entry.Message.Contains("alice@example.test", StringComparison.Ordinal).ShouldBeFalse();
        entry.State.Any(value => value.Value?.ToString()?.Contains("alice@example.test", StringComparison.Ordinal) == true).ShouldBeFalse();
        entry.State.ShouldContain(value => value.Key == "StatusCode" && value.Value?.ToString() == "BadRequest");
        entry.State.ShouldContain(value => value.Key == "OutcomeKind" && value.Value?.ToString() == "MalformedBody");
    }

    [Fact]
    public async Task CreateCustomer_tags_failure_activity_without_response_body()
    {
        // Arrange
        const string sensitiveValue = "alice@example.test";
        var stoppedActivities = new ConcurrentQueue<Activity>();
        using var listener = AdminContractsClientTelemetryTestsHelpers.CreateActivityListener(stoppedActivities);
        using var rootActivity = AdminContractsClientTelemetryTestsHelpers.StartRootActivity();
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ =>
            CatalogToursApiClientTestsHelpers.JsonResponse($"not json {sensitiveValue}", HttpStatusCode.BadRequest));
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient);

        // Act
        var outcome = await sut.CreateCustomer(BuildCreateCustomerDto(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
        var activity = AdminContractsClientTelemetryTestsHelpers.SingleActivity(
            stoppedActivities,
            rootActivity,
            "customers.create");
        activity.DisplayName.ShouldBe("customers.create");
        activity.Kind.ShouldBe(ActivityKind.Client);
        activity.Tags.ShouldContain(new KeyValuePair<string, string?>("viajantes.api_area", "admin"));
        activity.Tags.ShouldContain(new KeyValuePair<string, string?>("viajantes.operation", "customers.create"));
        activity.TagObjects.ShouldContain(new KeyValuePair<string, object?>("http.response.status_code", 400));
        activity.Tags.ShouldContain(new KeyValuePair<string, string?>("viajantes.admin_command.outcome", "MalformedBody"));
        activity.Tags.Any(tag => tag.Value?.Contains(sensitiveValue, StringComparison.Ordinal) == true).ShouldBeFalse();
        activity.Baggage.Any(item => item.Value?.Contains(sensitiveValue, StringComparison.Ordinal) == true).ShouldBeFalse();
        activity.Events
            .SelectMany(@event => @event.Tags)
            .Any(tag => tag.Value?.ToString()?.Contains(sensitiveValue, StringComparison.Ordinal) == true)
            .ShouldBeFalse();
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, HttpOutcomeKind.UnexpectedStatus)]
    [InlineData(HttpStatusCode.NoContent, HttpOutcomeKind.UnexpectedStatus)]
    [InlineData(HttpStatusCode.NotFound, HttpOutcomeKind.NotFound)]
    [InlineData(HttpStatusCode.Unauthorized, HttpOutcomeKind.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden, HttpOutcomeKind.Forbidden)]
    [InlineData(HttpStatusCode.Conflict, HttpOutcomeKind.Conflict)]
    [InlineData(HttpStatusCode.TooManyRequests, HttpOutcomeKind.UnexpectedStatus)]
    public async Task CreateCustomer_returns_status_outcome_for_non_validation_failures(
        HttpStatusCode statusCode,
        HttpOutcomeKind expectedKind)
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => new HttpResponseMessage(statusCode));
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient);

        // Act
        var outcome = await sut.CreateCustomer(BuildCreateCustomerDto(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(expectedKind);
        outcome.StatusCode.ShouldBe(statusCode);
    }

    [Fact]
    public async Task UpdateCustomer_sends_put_request()
    {
        // Arrange
        var customerId = Guid.Parse("44444444-4444-4444-4444-444444444444");
        var requestPath = string.Empty;
        var requestMethod = string.Empty;
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            requestPath = request.RequestUri?.AbsolutePath ?? string.Empty;
            requestMethod = request.Method.Method;
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient);

        // Act
        var outcome = await sut.UpdateCustomer(customerId, BuildUpdateCustomerDto(), TestContext.Current.CancellationToken);

        // Assert
        requestPath.ShouldBe($"/api/v1/customers/{customerId}");
        requestMethod.ShouldBe(HttpMethods.Put);
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
    }

    [Fact]
    public async Task ImportCustomers_returns_import_result()
    {
        // Arrange
        var requestPath = string.Empty;
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            requestPath = request.RequestUri?.AbsolutePath ?? string.Empty;
            return CatalogToursApiClientTestsHelpers.JsonResponse("""
                { "successCount": 1, "errorCount": 0 }
                """);
        });
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient);

        // Act
        var outcome = await sut.ImportCustomers(new byte[] { 1, 2, 3 }, "customers.csv", TestContext.Current.CancellationToken);

        // Assert
        requestPath.ShouldBe("/api/v1/customers/import");
        var result = outcome.Value.ShouldNotBeNull();
        result.SuccessCount.ShouldBe(1);
    }

    [Fact]
    public async Task CommitImportWithResolutions_returns_import_result()
    {
        // Arrange
        var requestPath = string.Empty;
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            requestPath = request.RequestUri?.AbsolutePath ?? string.Empty;
            return CatalogToursApiClientTestsHelpers.JsonResponse("""
                { "successCount": 2, "errorCount": 0 }
                """);
        });
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient);

        // Act
        var outcome = await sut.CommitImportWithResolutions(
            new byte[] { 1, 2, 3 },
            "customers.csv",
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["alice@example.test"] = "overwrite" },
            null,
            TestContext.Current.CancellationToken);

        // Assert
        requestPath.ShouldBe("/api/v1/customers/import/commit");
        var result = outcome.Value.ShouldNotBeNull();
        result.SuccessCount.ShouldBe(2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ImportCustomers_serializes_the_exact_memory_slice(bool reportProgress)
    {
        // Arrange
        byte[] buffer = [0, 1, 2, 3, 4];
        byte[] sent = [];
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(async (request, ct) =>
        {
            var multipart = (MultipartFormDataContent)request.Content.ShouldNotBeNull();
            sent = await multipart.ShouldHaveSingleItem().ReadAsByteArrayAsync(ct);
            return CatalogToursApiClientTestsHelpers.JsonResponse("""{ "successCount": 1, "errorCount": 0 }""");
        });
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient);
        IProgress<long>? progress = reportProgress ? new Progress<long>() : null;

        // Act
        var outcome = await sut.ImportCustomers(buffer.AsMemory(1, 3), "customers.csv", progress, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        sent.ShouldBe([1, 2, 3]);
    }

    [Fact]
    public async Task ImportCustomers_reports_only_file_bytes_written_to_the_transport()
    {
        // Arrange
        var fileContent = new byte[100];
        var reportedBytes = new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(async (request, ct) =>
        {
            await request.Content.ShouldNotBeNull().CopyToAsync(Stream.Null, ct);
            return CatalogToursApiClientTestsHelpers.JsonResponse("""
                { "successCount": 1, "errorCount": 0 }
                """);
        });
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient);
        var progress = new Progress<long>(bytes => reportedBytes.TrySetResult(bytes));

        // Act
        _ = await sut.ImportCustomers(fileContent, "customers.csv", progress, TestContext.Current.CancellationToken);
        var transferredBytes = await reportedBytes.Task.WaitAsync(TestContext.Current.CancellationToken);

        // Assert
        transferredBytes.ShouldBe(fileContent.LongLength);
    }

    [Fact]
    public async Task ImportCustomers_propagates_cancellation_to_the_HTTP_request()
    {
        // Arrange
        var requestStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(async (_, ct) =>
        {
            requestStarted.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient);
        using var requestCancellation = new CancellationTokenSource();

        // Act
        var import = sut.ImportCustomers(new byte[] { 1, 2, 3 }, "customers.csv", null, requestCancellation.Token);
        await requestStarted.Task.WaitAsync(TestContext.Current.CancellationToken);
        await requestCancellation.CancelAsync();
        Func<Task> action = async () => await import;

        // Assert
        _ = await action.ShouldThrow<OperationCanceledException>();
    }

    [Fact]
    public async Task CommitImportWithResolutions_reports_only_file_bytes_written_to_the_transport()
    {
        // Arrange
        var fileContent = new byte[100];
        var reportedBytes = new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(async (request, ct) =>
        {
            await request.Content.ShouldNotBeNull().CopyToAsync(Stream.Null, ct);
            return CatalogToursApiClientTestsHelpers.JsonResponse("""
                { "successCount": 1, "errorCount": 0 }
                """);
        });
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient);
        var progress = new Progress<long>(bytes => reportedBytes.TrySetResult(bytes));

        // Act
        _ = await sut.CommitImportWithResolutions(
            fileContent,
            "customers.csv",
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["alice@example.test"] = "overwrite" },
            progress,
            TestContext.Current.CancellationToken);
        var transferredBytes = await reportedBytes.Task.WaitAsync(TestContext.Current.CancellationToken);

        // Assert
        transferredBytes.ShouldBe(fileContent.LongLength);
    }

    [Fact]
    public async Task CommitImportWithResolutions_propagates_cancellation_to_the_HTTP_request()
    {
        // Arrange
        var requestStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(async (_, ct) =>
        {
            requestStarted.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient);
        using var requestCancellation = new CancellationTokenSource();

        // Act
        var commit = sut.CommitImportWithResolutions(
            new byte[] { 1, 2, 3 },
            "customers.csv",
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["alice@example.test"] = "overwrite" },
            null,
            requestCancellation.Token);
        await requestStarted.Task.WaitAsync(TestContext.Current.CancellationToken);
        await requestCancellation.CancelAsync();
        Func<Task> action = async () => await commit;

        // Assert
        _ = await action.ShouldThrow<OperationCanceledException>();
    }

    [Fact]
    public async Task Customer_option_search_posts_the_query_limit_and_excluded_customer_and_reads_the_matches()
    {
        // Arrange
        var excludedCustomerId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var request = string.Empty;
        string? body = null;
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(async (message, ct) =>
        {
            request = $"{message.Method} {message.RequestUri?.PathAndQuery}";
            body = message.Content is null ? null : await message.Content.ReadAsStringAsync(ct);
            return CatalogToursApiClientTestsHelpers.JsonResponse("""
                {"items":[{"id":"11111111-1111-1111-1111-111111111111","firstName":"Alice","lastName":"Rider",
                           "email":"alice@example.test","bikeType":1}],"total":12}
                """);
        });
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient);

        // Act
        var outcome = await sut.SearchCustomerOptions(
            new CustomerOptionSearchDto("ali", 10, excludedCustomerId), TestContext.Current.CancellationToken);

        // Assert
        request.ShouldBe("POST /api/v1/customers/options/search");
        body.ShouldBe("""{"query":"ali","limit":10,"excludedCustomerId":"22222222-2222-2222-2222-222222222222"}""");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var options = outcome.Value.ShouldNotBeNull();
        options.Total.ShouldBe(12);
        options.Items.ShouldHaveSingleItem().Email.ShouldBe("alice@example.test");
    }

    [Fact]
    public async Task Customer_option_search_requires_a_request()
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => CatalogToursApiClientTestsHelpers.JsonResponse("{}"));
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient);
        Func<Task> search = async () => await sut.SearchCustomerOptions(null!, TestContext.Current.CancellationToken);

        // Act
        var exception = await search.ShouldThrow<ArgumentNullException>();

        // Assert
        exception.ParamName.ShouldBe("request");
    }

    [Fact]
    public async Task CommitImportWithResolutions_without_progress_posts_the_file_to_the_commit_route()
    {
        // Arrange
        var request = string.Empty;
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(message =>
        {
            request = $"{message.Method} {message.RequestUri?.AbsolutePath}";
            return CatalogToursApiClientTestsHelpers.JsonResponse("""
                { "successCount": 2, "errorCount": 0 }
                """);
        });
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient);

        // Act
        var outcome = await sut.CommitImportWithResolutions(
            new byte[] { 1, 2, 3 },
            "customers.csv",
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["alice@example.test"] = "overwrite" },
            TestContext.Current.CancellationToken);

        // Assert
        request.ShouldBe("POST /api/v1/customers/import/commit");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        outcome.Value.ShouldNotBeNull().SuccessCount.ShouldBe(2);
    }

    [Fact]
    public async Task A_client_without_progress_support_imports_through_its_plain_overloads()
    {
        // Arrange
        var fileContent = new byte[] { 1, 2, 3 };
        var resolutions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["alice@example.test"] = "keep" };
        var progress = new Progress<long>();
        var client = new ProgressUnawareCustomersApiClient();
        ICustomersApiClient sut = client;

        // Act
        var import = await sut.ImportCustomers(fileContent, "customers.csv", progress, TestContext.Current.CancellationToken);
        var commit = await sut.CommitImportWithResolutions(fileContent, "customers.csv", resolutions, progress, TestContext.Current.CancellationToken);

        // Assert
        import.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        import.Value.ShouldNotBeNull().SuccessCount.ShouldBe(3);
        commit.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        commit.Value.ShouldNotBeNull().SuccessCount.ShouldBe(1);
        client.ImportedFileNames.ShouldBe(["customers.csv"]);
        client.CommittedResolutions.ShouldHaveSingleItem().ShouldBeSameAs(resolutions);
    }

    [Fact]
    public async Task CreateCustomer_reports_and_logs_a_transport_failure_without_a_status()
    {
        // Arrange
        var logger = new RecordingLogger<CustomersApiClient>();
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => throw new HttpRequestException("synthetic transport failure"));
        var sut = CustomersApiClientTestsHelpers.CreateSut(httpClient, logger);

        // Act
        var outcome = await sut.CreateCustomer(BuildCreateCustomerDto(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.TransportFailure);
        outcome.StatusCode.ShouldBeNull();
        var entry = logger.Records.ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Warning);
        entry.State.ShouldContain(value => value.Key == "OutcomeKind" && value.Value?.ToString() == "TransportFailure");
    }
}
