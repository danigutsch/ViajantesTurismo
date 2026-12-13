using System.Net;
using System.Text.Json;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Endpoints;

/// <summary>Verifies the rejection and pending-projection responses of the tour presentation and publication routes.</summary>
public sealed class CatalogTourManagementEndpointTests
{
    private const string EmptyTourPath = "/api/v1/catalog/tours/00000000-0000-0000-0000-000000000000";

    [Fact]
    public async Task Tour_details_reject_the_empty_tour_identifier()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri(EmptyTourPath, UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("/publish")]
    [InlineData("/unpublish")]
    public async Task Publication_changes_reject_the_empty_tour_identifier(string action)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PostAsJsonAsync(
            new Uri(EmptyTourPath + action, UriKind.Relative), new CatalogTourPublicationRequest { ExpectedVersion = 1 }, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Presentation_update_rejects_the_empty_tour_identifier()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PutAsJsonAsync(
            new Uri(EmptyTourPath + "/presentation", UriKind.Relative),
            new UpsertCatalogTourPresentationRequest { Title = "Andes", Slug = "andes", ExpectedVersion = 1 },
            ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("/publish")]
    [InlineData("/unpublish")]
    public async Task Publication_changes_require_a_positive_expected_version(string action)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PostAsJsonAsync(
            scenario.TourPath(action), new CatalogTourPublicationRequest { ExpectedVersion = 0 }, ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        problem.GetProperty("errors").GetProperty("ExpectedVersion")[0].GetString().ShouldBe("ExpectedVersion must be at least 1.");
    }

    [Fact]
    public async Task Presentation_update_requires_a_positive_expected_version()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PutAsJsonAsync(
            scenario.TourPath("/presentation"),
            new UpsertCatalogTourPresentationRequest { Title = "Andes", Slug = "andes", ExpectedVersion = 0 },
            ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        problem.GetProperty("errors").GetProperty("ExpectedVersion")[0].GetString().ShouldBe("ExpectedVersion must be at least 1.");
    }

    [Theory]
    [InlineData("/publish")]
    [InlineData("/unpublish")]
    public async Task Publication_changes_return_not_found_for_an_unknown_tour(string action)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();
        var unknown = new Uri($"/api/v1/catalog/tours/{Guid.CreateVersion7()}{action}", UriKind.Relative);

        // Act
        using var response = await client.PostAsJsonAsync(unknown, new CatalogTourPublicationRequest { ExpectedVersion = 1 }, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Presentation_update_returns_not_found_for_an_unknown_tour()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();
        var unknown = new Uri($"/api/v1/catalog/tours/{Guid.CreateVersion7()}/presentation", UriKind.Relative);

        // Act
        using var response = await client.PutAsJsonAsync(
            unknown, new UpsertCatalogTourPresentationRequest { Title = "Alps", Slug = "alps", ExpectedVersion = 1 }, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("/publish", "The tour changed while publication was in progress. Reload it and try again.")]
    [InlineData("/unpublish", "The tour changed while unpublication was in progress. Reload it and try again.")]
    public async Task Publication_changes_based_on_a_stale_version_are_conflicts(string action, string expectedDetail)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PostAsJsonAsync(
            scenario.TourPath(action), new CatalogTourPublicationRequest { ExpectedVersion = scenario.Version + 4 }, ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        problem.GetProperty("detail").GetString().ShouldBe(expectedDetail);
        problem.GetProperty("code").GetString().ShouldBe("concurrency_conflict");
    }

    [Fact]
    public async Task Publishing_a_draft_without_a_summary_is_a_validation_problem()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PostAsJsonAsync(
            scenario.TourPath("/publish"), new CatalogTourPublicationRequest { ExpectedVersion = scenario.Version }, ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        problem.GetProperty("errors").GetProperty("Summary")[0].GetString()
            .ShouldBe("Catalog tours require a title, summary, and slug before publication.");
    }

    [Fact]
    public async Task Publishing_a_retired_tour_is_a_conflict()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        var retiredVersion = await scenario.Retire(ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PostAsJsonAsync(
            scenario.TourPath("/publish"), new CatalogTourPublicationRequest { ExpectedVersion = retiredVersion }, ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        problem.GetProperty("detail").GetString().ShouldBe("Retired tours cannot be edited or published.");
    }

    [Fact]
    public async Task Unpublishing_points_to_the_tour_while_its_committed_projection_is_pending()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: true, ct);
        scenario.FailNextPublicationProjection();
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PostAsJsonAsync(
            scenario.TourPath("/unpublish"), new CatalogTourPublicationRequest { ExpectedVersion = scenario.Version }, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        response.Headers.Location.ShouldBe(scenario.TourPath());
    }

    [Fact]
    public async Task Changing_the_presentation_of_a_published_tour_is_a_conflict()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: true, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PutAsJsonAsync(
            scenario.TourPath("/presentation"),
            new UpsertCatalogTourPresentationRequest { Title = "Andes by bike", Slug = scenario.Slug, ExpectedVersion = scenario.Version },
            ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        problem.GetProperty("detail").GetString().ShouldBe("Published tours must be unpublished before their presentation can change.");
    }

    [Fact]
    public async Task Presentation_update_points_to_the_tour_while_its_committed_projection_is_pending()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        scenario.FailPresentationProjections();
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PutAsJsonAsync(
            scenario.TourPath("/presentation"),
            new UpsertCatalogTourPresentationRequest { Title = "Andes by bike", Slug = scenario.Slug, ExpectedVersion = scenario.Version },
            ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        response.Headers.Location.ShouldBe(scenario.TourPath());
    }

    [Fact]
    public async Task Publishing_points_to_the_tour_while_its_committed_projection_is_pending()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();
        using var presented = await client.PutAsJsonAsync(
            scenario.TourPath("/presentation"),
            new UpsertCatalogTourPresentationRequest
            {
                Title = "Andes",
                Slug = scenario.Slug,
                Summary = "Ride the Andes.",
                ExpectedVersion = scenario.Version
            },
            ct);
        scenario.FailNextPublicationProjection();

        // Act
        using var response = await client.PostAsJsonAsync(
            scenario.TourPath("/publish"), new CatalogTourPublicationRequest { ExpectedVersion = scenario.Version + 1 }, ct);

        // Assert
        presented.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        response.Headers.Location.ShouldBe(scenario.TourPath());
    }
}
