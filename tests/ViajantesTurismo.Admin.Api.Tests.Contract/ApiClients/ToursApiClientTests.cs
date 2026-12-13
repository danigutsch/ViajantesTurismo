using SharedKernel.Testing.Logging;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http;
using HttpOutcomeKind = SharedKernel.HttpClients.HttpOutcomeKind;
using CatalogToursApiClientTestsHelpers = SharedKernel.Testing.Contracts.ContractHttpClientTestHelper;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.ContractCategory)]
public sealed class ToursApiClientTests
{
    [Fact]
    public async Task Reads_the_requested_tour_page_and_total()
    {
        // Arrange
        var requestPath = string.Empty;
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            requestPath = request.RequestUri?.PathAndQuery ?? string.Empty;
            return CatalogToursApiClientTestsHelpers.JsonResponse(
                $$"""{"items":[{{AdminApiClientTestsHelpers.TourJson}}],"total":31}""");
        });
        var sut = new ToursApiClient(httpClient);

        // Act
        var outcome = await sut.GetTourPage(2, TourPageSort.Name, descending: true, TestContext.Current.CancellationToken);

        // Assert
        requestPath.ShouldBe("/api/v1/tours/page?page=2&sort=Name&descending=True");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var page = outcome.Value.ShouldNotBeNull();
        page.Total.ShouldBe(31);
        page.Items.ShouldHaveSingleItem().Identifier.ShouldBe("TOUR-1");
    }

    [Fact]
    public async Task GetTourById_returns_tour_when_admin_API_returns_success()
    {
        var requestPath = string.Empty;
        var tourId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            requestPath = request.RequestUri?.PathAndQuery ?? string.Empty;
            return CatalogToursApiClientTestsHelpers.JsonResponse(AdminApiClientTestsHelpers.TourJson);
        });
        var sut = new ToursApiClient(httpClient);

        var outcome = await sut.GetTourById(tourId, TestContext.Current.CancellationToken);

        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var tour = outcome.Value.ShouldNotBeNull();
        requestPath.ShouldBe("/api/v1/tours/11111111-1111-1111-1111-111111111111");
        tour.Name.ShouldBe("First tour");
        tour.Links.ShouldBeNull();
    }

    [Fact]
    public async Task GetTourById_returns_null_when_admin_API_returns_not_found()
    {
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => new HttpResponseMessage(System.Net.HttpStatusCode.NotFound));
        var sut = new ToursApiClient(httpClient);

        var outcome = await sut.GetTourById(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        outcome.Kind.ShouldBe(HttpOutcomeKind.NotFound);
        outcome.Value.ShouldBeNull();
    }

    [Fact]
    public async Task GetTourById_returns_malformed_outcome_when_admin_API_returns_success_with_null_body()
    {
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => CatalogToursApiClientTestsHelpers.JsonResponse("null"));
        var sut = new ToursApiClient(httpClient);

        var outcome = await sut.GetTourById(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
        outcome.Value.ShouldBeNull();
    }

    [Fact]
    public async Task CreateTour_posts_tour_and_returns_success_outcome()
    {
        // Arrange
        var requestPath = string.Empty;
        var requestMethod = string.Empty;
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            requestPath = request.RequestUri?.PathAndQuery ?? string.Empty;
            requestMethod = request.Method.Method;
            return new HttpResponseMessage(System.Net.HttpStatusCode.Created)
            {
                Headers = { Location = new Uri("/api/v1/tours/11111111-1111-1111-1111-111111111111", UriKind.Relative) }
            };
        });
        var sut = new ToursApiClient(httpClient);

        // Act
        var outcome = await sut.CreateTour(AdminApiClientTestsHelpers.CreateTour(), TestContext.Current.CancellationToken);

        // Assert
        requestMethod.ShouldBe(HttpMethods.Post);
        requestPath.ShouldBe("/api/v1/tours");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        outcome.Location.ShouldNotBeNull();
        outcome.Location.ToString().ShouldBe("/api/v1/tours/11111111-1111-1111-1111-111111111111");
    }

    [Fact]
    public async Task CreateTour_returns_validation_problem_outcome()
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ =>
            CatalogToursApiClientTestsHelpers.JsonResponse(
                """
                {"errors":{"Name":["The Name field is required."]}}
                """,
                System.Net.HttpStatusCode.BadRequest));
        var sut = new ToursApiClient(httpClient);

        // Act
        var outcome = await sut.CreateTour(AdminApiClientTestsHelpers.CreateTour(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.ValidationProblem);
        outcome.ValidationErrors.ShouldNotBeNull();
        outcome.ValidationErrors["Name"][0].ShouldBe("The Name field is required.");
    }

    [Fact]
    public async Task CreateTour_returns_status_outcome_for_conflict()
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => new HttpResponseMessage(System.Net.HttpStatusCode.Conflict));
        var sut = new ToursApiClient(httpClient);

        // Act
        var outcome = await sut.CreateTour(AdminApiClientTestsHelpers.CreateTour(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        outcome.StatusCode.ShouldBe(System.Net.HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task UpdateTour_puts_tour_update()
    {
        var requestPath = string.Empty;
        var requestMethod = string.Empty;
        var ifMatch = string.Empty;
        var tourId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(request =>
        {
            requestPath = request.RequestUri?.PathAndQuery ?? string.Empty;
            requestMethod = request.Method.Method;
            ifMatch = request.Headers.IfMatch.ToString();
            return new HttpResponseMessage(System.Net.HttpStatusCode.NoContent);
        });
        var sut = new ToursApiClient(httpClient);

        var outcome = await sut.UpdateTour(tourId, AdminApiClientTestsHelpers.UpdateTour(), "\"7\"", TestContext.Current.CancellationToken);

        requestMethod.ShouldBe(HttpMethods.Put);
        ifMatch.ShouldBe("\"7\"");
        requestPath.ShouldBe("/api/v1/tours/11111111-1111-1111-1111-111111111111");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
    }

    [Fact]
    public async Task Tour_option_search_posts_the_query_and_limit_and_reads_the_matches()
    {
        // Arrange
        var request = string.Empty;
        string? body = null;
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(async (message, ct) =>
        {
            request = $"{message.Method} {message.RequestUri?.PathAndQuery}";
            body = message.Content is null ? null : await message.Content.ReadAsStringAsync(ct);
            return CatalogToursApiClientTestsHelpers.JsonResponse("""
                {"items":[{"id":"11111111-1111-1111-1111-111111111111","name":"First tour","identifier":"TOUR-1","startDate":"2026-08-01"}],
                 "total":14}
                """);
        });
        var sut = new ToursApiClient(httpClient);

        // Act
        var outcome = await sut.SearchTourOptions(new TourOptionSearchDto("first", 10), TestContext.Current.CancellationToken);

        // Assert
        request.ShouldBe("POST /api/v1/tours/options/search");
        body.ShouldBe("""{"query":"first","limit":10}""");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var options = outcome.Value.ShouldNotBeNull();
        options.Total.ShouldBe(14);
        options.Items.ShouldHaveSingleItem().Identifier.ShouldBe("TOUR-1");
    }

    [Fact]
    public async Task Tour_option_search_requires_a_request()
    {
        // Arrange
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => CatalogToursApiClientTestsHelpers.JsonResponse("{}"));
        var sut = new ToursApiClient(httpClient);
        Func<Task> search = async () => await sut.SearchTourOptions(null!, TestContext.Current.CancellationToken);

        // Act
        var exception = await search.ShouldThrow<ArgumentNullException>();

        // Assert
        exception.ParamName.ShouldBe("request");
    }

    [Fact]
    public async Task CreateTour_logs_non_success_outcome_without_response_body()
    {
        // Arrange
        var logger = new RecordingLogger<ToursApiClient>();
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ =>
            CatalogToursApiClientTestsHelpers.JsonResponse("not json TOUR-SECRET", System.Net.HttpStatusCode.BadRequest));
        var sut = new ToursApiClient(httpClient, logger);

        // Act
        var outcome = await sut.CreateTour(AdminApiClientTestsHelpers.CreateTour(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
        var entry = logger.Records.ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Warning);
        entry.Message.ShouldBe("Tour create returned BadRequest with outcome MalformedBody.");
        entry.Message.Contains("TOUR-SECRET", StringComparison.Ordinal).ShouldBeFalse();
        entry.State.Any(value => value.Value?.ToString()?.Contains("TOUR-SECRET", StringComparison.Ordinal) == true).ShouldBeFalse();
    }

    [Fact]
    public async Task CreateTour_does_not_log_a_successful_outcome()
    {
        // Arrange
        var logger = new RecordingLogger<ToursApiClient>();
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => new HttpResponseMessage(System.Net.HttpStatusCode.Created));
        var sut = new ToursApiClient(httpClient, logger);

        // Act
        var outcome = await sut.CreateTour(AdminApiClientTestsHelpers.CreateTour(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        logger.Records.ShouldBeEmpty();
    }

    [Fact]
    public async Task CreateTour_tags_its_activity_with_the_status_and_outcome()
    {
        // Arrange
        var stoppedActivities = new ConcurrentQueue<Activity>();
        using var listener = AdminContractsClientTelemetryTestsHelpers.CreateActivityListener(stoppedActivities);
        using var rootActivity = AdminContractsClientTelemetryTestsHelpers.StartRootActivity();
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => new HttpResponseMessage(System.Net.HttpStatusCode.Conflict));
        var sut = new ToursApiClient(httpClient);

        // Act
        var outcome = await sut.CreateTour(AdminApiClientTestsHelpers.CreateTour(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        var activity = AdminContractsClientTelemetryTestsHelpers.SingleActivity(stoppedActivities, rootActivity, "tours.create");
        activity.Kind.ShouldBe(ActivityKind.Client);
        activity.Tags.ShouldContain(new KeyValuePair<string, string?>("viajantes.api_area", "admin"));
        activity.Tags.ShouldContain(new KeyValuePair<string, string?>("viajantes.operation", "tours.create"));
        activity.TagObjects.ShouldContain(new KeyValuePair<string, object?>("http.response.status_code", 409));
        activity.Tags.ShouldContain(new KeyValuePair<string, string?>("viajantes.admin_command.outcome", "Conflict"));
    }

    [Fact]
    public async Task CreateTour_reports_a_transport_failure_without_a_status()
    {
        // Arrange
        var stoppedActivities = new ConcurrentQueue<Activity>();
        using var listener = AdminContractsClientTelemetryTestsHelpers.CreateActivityListener(stoppedActivities);
        using var rootActivity = AdminContractsClientTelemetryTestsHelpers.StartRootActivity();
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => throw new HttpRequestException("synthetic transport failure"));
        var sut = new ToursApiClient(httpClient);

        // Act
        var outcome = await sut.CreateTour(AdminApiClientTestsHelpers.CreateTour(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.TransportFailure);
        outcome.StatusCode.ShouldBeNull();
        var activity = AdminContractsClientTelemetryTestsHelpers.SingleActivity(stoppedActivities, rootActivity, "tours.create");
        activity.TagObjects.Any(tag => tag.Key == "http.response.status_code").ShouldBeFalse();
        activity.Tags.ShouldContain(new KeyValuePair<string, string?>("viajantes.admin_command.outcome", "TransportFailure"));
    }
}
