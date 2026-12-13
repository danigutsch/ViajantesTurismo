using System.Net;
using System.Text.Json;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Endpoints;

/// <summary>Verifies how the gallery editor routes report rejected placements.</summary>
public sealed class CatalogGalleryEditorEndpointTests
{
    [Fact]
    public async Task Placement_returns_not_found_for_an_unknown_tour()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();
        var unknown = new Uri($"/api/v1/catalog/tours/{Guid.CreateVersion7()}/gallery-editor", UriKind.Relative);

        // Act
        using var response = await client.PutAsJsonAsync(
            unknown, new QueueCatalogGalleryPlacementRequest { StreamVersion = 1, AcceptedPlacementSequence = 0, PhotoIds = [] }, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Placement_based_on_an_outdated_accepted_sequence_is_a_conflict()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PutAsJsonAsync(
            scenario.TourPath("/gallery-editor"),
            new QueueCatalogGalleryPlacementRequest { StreamVersion = scenario.Version, AcceptedPlacementSequence = 5, PhotoIds = [] },
            ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        problem.GetProperty("detail").GetString().ShouldBe("Gallery placement changed. Read the current gallery before editing.");
        problem.GetProperty("code").GetString().ShouldBe("concurrency_conflict");
    }

    [Fact]
    public async Task Placement_on_a_published_tour_is_forbidden_without_publication_permission()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: true, ct);
        using var client = scenario.CreateClient("Operator");

        // Act
        using var response = await client.PutAsJsonAsync(
            scenario.TourPath("/gallery-editor"),
            new QueueCatalogGalleryPlacementRequest { StreamVersion = scenario.Version, AcceptedPlacementSequence = 0, PhotoIds = [] },
            ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Placement_of_a_photo_that_is_not_linked_to_the_tour_is_a_validation_problem()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PutAsJsonAsync(
            scenario.TourPath("/gallery-editor"),
            new QueueCatalogGalleryPlacementRequest
            {
                StreamVersion = scenario.Version,
                AcceptedPlacementSequence = 0,
                PhotoIds = [Guid.CreateVersion7()]
            },
            ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        problem.GetProperty("errors").EnumerateObject().ShouldNotBeEmpty();
    }

    [Fact]
    public async Task Placement_based_on_a_stale_stream_version_is_a_conflict()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PutAsJsonAsync(
            scenario.TourPath("/gallery-editor"),
            new QueueCatalogGalleryPlacementRequest { StreamVersion = scenario.Version + 3, AcceptedPlacementSequence = 0, PhotoIds = [] },
            ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        problem.GetProperty("detail").GetString().ShouldBe("The tour changed while this edit was in progress. Reload it and try again.");
        problem.GetProperty("code").GetString().ShouldBe("concurrency_conflict");
    }
}
