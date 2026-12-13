using System.Net;
using System.Text.Json;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Endpoints;

/// <summary>Verifies how the tour routes answer changes that the tour's publication, retirement or gallery state forbids.</summary>
public sealed class CatalogTourLifecycleEndpointTests
{
    [Fact]
    public async Task Presentation_of_a_published_tour_cannot_change_until_it_is_unpublished()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: true, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PutAsJsonAsync(
            scenario.TourPath("/presentation"),
            new UpsertCatalogTourPresentationRequest { Title = "Andes by bike", Slug = "andes", ExpectedVersion = scenario.Version },
            ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        problem.GetProperty("detail").GetString()
            .ShouldBe("Published tours must be unpublished before their presentation can change.");
        problem.GetProperty("code").GetString().ShouldBe("tour_published");
    }

    [Fact]
    public async Task A_retired_tour_cannot_be_published()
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
        problem.GetProperty("code").GetString().ShouldBe("tour_retired");
    }

    [Fact]
    public async Task A_draft_without_a_summary_cannot_be_published()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PostAsJsonAsync(
            scenario.TourPath("/publish"), new CatalogTourPublicationRequest { ExpectedVersion = scenario.Version }, ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        using var publicTour = await client.GetAsync(new Uri($"/api/v1/public/catalog/tours/{scenario.Slug}", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        problem.GetProperty("errors").GetProperty("Summary")[0].GetString()
            .ShouldBe("Catalog tours require a title, summary, and slug before publication.");
        publicTour.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Unpublishing_a_published_tour_removes_it_from_the_public_site()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: true, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PostAsJsonAsync(
            scenario.TourPath("/unpublish"), new CatalogTourPublicationRequest { ExpectedVersion = scenario.Version }, ct);
        using var publicTour = await client.GetAsync(new Uri($"/api/v1/public/catalog/tours/{scenario.Slug}", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        publicTour.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

}
