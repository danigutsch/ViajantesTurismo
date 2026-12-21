using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Contracts.Http;

namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

[TestScope(TestScope.Component)]
public sealed class CatalogGalleryDiagnosticsApiClientTests
{
    private const string Tour = "11111111-2222-3333-4444-555555555555";
    private const string Intent = "0190f7a4-5c2e-7d11-8a3b-4c5d6e7f8091";

    [Fact]
    public async Task Diagnostics_use_the_audited_export_route_for_the_requested_placement()
    {
        // Arrange
        using var api = RecordedApi.Replying(CatalogGalleryPlacementJson.Placement(Tour, 7, Intent));
        var sut = new CatalogGalleryOperationsApiClient(api.Client);

        // Act
        var outcome = await sut.ReadDiagnostics(Guid.Parse(Tour), 7, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        api.Path.ShouldBe($"/api/v1/catalog/operations/gallery/{Tour}/placements/7/diagnostics");
        outcome.Value.ShouldNotBeNull().IntentId.ShouldBe(Guid.Parse(Intent));
    }

    [Fact]
    public async Task Diagnostics_for_another_placement_are_malformed()
    {
        // Arrange
        using var api = RecordedApi.Replying(CatalogGalleryPlacementJson.Placement(Tour, 8, Intent));
        var sut = new CatalogGalleryOperationsApiClient(api.Client);

        // Act
        var outcome = await sut.ReadDiagnostics(Guid.Parse(Tour), 7, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
    }

    [Fact]
    public async Task Diagnostics_for_another_tour_are_malformed()
    {
        // Arrange
        const string otherTour = "99999999-2222-3333-4444-555555555555";
        using var api = RecordedApi.Replying(CatalogGalleryPlacementJson.Placement(otherTour, 7, Intent));
        var sut = new CatalogGalleryOperationsApiClient(api.Client);

        // Act
        var outcome = await sut.ReadDiagnostics(Guid.Parse(Tour), 7, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
        outcome.Message.ShouldBe("Catalog Gallery response contained invalid placement metadata.");
    }
}
