using System.Net;
using SharedKernel.Testing.Logging;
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
        using var api = RecordedApi.Replying(
                $$"""{"items":[{{AdminApiClientTestsHelpers.TourJson}}],"total":31}""");
        var sut = new ToursApiClient(api.Client);

        // Act
        var outcome = await sut.GetTourPage(2, TourPageSort.Name, descending: true, TestContext.Current.CancellationToken);

        // Assert
        api.Path.ShouldBe("/api/v1/tours/page?page=2&sort=Name&descending=True");
        var page = outcome.ShouldSucceed();
        page.Total.ShouldBe(31);
        page.Items.ShouldHaveSingleItem().Identifier.ShouldBe("TOUR-1");
    }

    [Fact]
    public async Task GetTourById_returns_tour_when_admin_API_returns_success()
    {
        // Arrange
        var tourId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        using var api = RecordedApi.Replying(AdminApiClientTestsHelpers.TourJson);
        var sut = new ToursApiClient(api.Client);

        // Act
        var outcome = await sut.GetTourById(tourId, TestContext.Current.CancellationToken);

        // Assert
        var tour = outcome.ShouldSucceed();
        api.Path.ShouldBe("/api/v1/tours/11111111-1111-1111-1111-111111111111");
        tour.Name.ShouldBe("First tour");
        tour.Links.ShouldBeNull();
    }

    [Fact]
    public async Task GetTourById_returns_null_when_admin_API_returns_not_found()
    {
        // Arrange
        using var api = RecordedApi.Replying(HttpStatusCode.NotFound);
        var sut = new ToursApiClient(api.Client);

        // Act
        var outcome = await sut.GetTourById(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldHaveNoValue(HttpOutcomeKind.NotFound);
    }

    [Fact]
    public async Task GetTourById_returns_malformed_outcome_when_admin_API_returns_success_with_null_body()
    {
        // Arrange
        using var api = RecordedApi.Replying("null");
        var sut = new ToursApiClient(api.Client);

        // Act
        var outcome = await sut.GetTourById(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldHaveNoValue(HttpOutcomeKind.MalformedBody);
    }

    [Fact]
    public async Task CreateTour_posts_tour_and_returns_success_outcome()
    {
        // Arrange
        var location = new Uri("/api/v1/tours/11111111-1111-1111-1111-111111111111", UriKind.Relative);
        using var api = RecordedApi.Creating(location);
        var sut = new ToursApiClient(api.Client);

        // Act
        var outcome = await sut.CreateTour(AdminApiClientTestsHelpers.CreateTour(), TestContext.Current.CancellationToken);

        // Assert
        api.Request.ShouldBe("POST /api/v1/tours");
        outcome.ShouldBeCreated(location);
    }

    [Fact]
    public async Task CreateTour_returns_validation_problem_outcome()
    {
        // Arrange
        using var api = RecordedApi.Replying(
            """
            {"errors":{"Name":["The Name field is required."]}}
            """,
            HttpStatusCode.BadRequest);
        var sut = new ToursApiClient(api.Client);

        // Act
        var outcome = await sut.CreateTour(AdminApiClientTestsHelpers.CreateTour(), TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldBeValidationProblem("Name", "The Name field is required.");
    }

    [Fact]
    public async Task CreateTour_returns_status_outcome_for_conflict()
    {
        // Arrange
        using var api = RecordedApi.Replying(HttpStatusCode.Conflict);
        var sut = new ToursApiClient(api.Client);

        // Act
        var outcome = await sut.CreateTour(AdminApiClientTestsHelpers.CreateTour(), TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldBeRefused(HttpOutcomeKind.Conflict, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task UpdateTour_puts_tour_update()
    {
        // Arrange
        var tourId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        using var api = RecordedApi.Replying(HttpStatusCode.NoContent);
        var sut = new ToursApiClient(api.Client);

        // Act
        var outcome = await sut.UpdateTour(tourId, AdminApiClientTestsHelpers.UpdateTour(), "\"7\"", TestContext.Current.CancellationToken);

        // Assert
        api.Request.ShouldBe("PUT /api/v1/tours/11111111-1111-1111-1111-111111111111");
        api.HeaderValues("If-Match").ShouldHaveSingleItem().ShouldBe("\"7\"");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
    }

    [Fact]
    public async Task Tour_option_search_posts_the_query_and_limit_and_reads_the_matches()
    {
        // Arrange
        using var api = RecordedApi.Replying("""
            {"items":[{"id":"11111111-1111-1111-1111-111111111111","name":"First tour","identifier":"TOUR-1","startDate":"2026-08-01"}],
             "total":14}
            """);
        var sut = new ToursApiClient(api.Client);

        // Act
        var outcome = await sut.SearchTourOptions(new TourOptionSearchDto("first", 10), TestContext.Current.CancellationToken);

        // Assert
        api.Request.ShouldBe("POST /api/v1/tours/options/search");
        api.Body.ShouldBe("""{"query":"first","limit":10}""");
        var options = outcome.ShouldSucceed();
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
        using var api = RecordedApi.Replying("not json TOUR-SECRET", HttpStatusCode.BadRequest);
        var sut = new ToursApiClient(api.Client, logger);

        // Act
        var outcome = await sut.CreateTour(AdminApiClientTestsHelpers.CreateTour(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
        var entry = logger.Records.ShouldHaveSingleItem();
        entry.ShouldBeWarning("Tour create returned BadRequest with outcome MalformedBody.");
        entry.ShouldNotLog("TOUR-SECRET");
    }

    [Fact]
    public async Task CreateTour_does_not_log_a_successful_outcome()
    {
        // Arrange
        var logger = new RecordingLogger<ToursApiClient>();
        using var api = RecordedApi.Replying(HttpStatusCode.Created);
        var sut = new ToursApiClient(api.Client, logger);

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
        using var activities = new ClientActivityRecording();
        using var api = RecordedApi.Replying(HttpStatusCode.Conflict);
        var sut = new ToursApiClient(api.Client);

        // Act
        var outcome = await sut.CreateTour(AdminApiClientTestsHelpers.CreateTour(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Conflict);
        activities.Of("tours.create").ShouldBeClientCall("tours.create", 409, "Conflict");
    }

    [Fact]
    public async Task CreateTour_reports_a_transport_failure_without_a_status()
    {
        // Arrange
        using var activities = new ClientActivityRecording();
        using var httpClient = CatalogToursApiClientTestsHelpers.CreateClient(_ => throw new HttpRequestException("synthetic transport failure"));
        var sut = new ToursApiClient(httpClient);

        // Act
        var outcome = await sut.CreateTour(AdminApiClientTestsHelpers.CreateTour(), TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.TransportFailure);
        outcome.StatusCode.ShouldBeNull();
        activities.Of("tours.create").ShouldReportOutcomeWithoutStatus("TransportFailure");
    }
}
