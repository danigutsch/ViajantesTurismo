using System.Net;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using SharedKernel.Testing.Contracts;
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
        string? path = null;
        using var client = ContractHttpClientTestHelper.CreateClient(request =>
        {
            path = request.RequestUri?.AbsolutePath;
            return ContractHttpClientTestHelper.JsonResponse(
                $$"""{"catalogTourId":"{{Tour}}","sequence":7,"intentId":"{{Intent}}","status":0,"revision":null,"acceptedAt":"2026-11-28T10:00:00Z","terminalAt":null}""",
                HttpStatusCode.OK);
        });
        var sut = new CatalogGalleryOperationsApiClient(client);

        // Act
        var outcome = await sut.ReadDiagnostics(Guid.Parse(Tour), 7, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        path.ShouldBe($"/api/v1/catalog/operations/gallery/{Tour}/placements/7/diagnostics");
        outcome.Value.ShouldNotBeNull().IntentId.ShouldBe(Guid.Parse(Intent));
    }

    [Fact]
    public async Task Diagnostics_for_another_placement_are_malformed()
    {
        // Arrange
        using var client = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse(
            $$"""{"catalogTourId":"{{Tour}}","sequence":8,"intentId":"{{Intent}}","status":0,"revision":null,"acceptedAt":"2026-11-28T10:00:00Z","terminalAt":null}""",
            HttpStatusCode.OK));
        var sut = new CatalogGalleryOperationsApiClient(client);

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
        using var client = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse(
            $$"""{"catalogTourId":"{{otherTour}}","sequence":7,"intentId":"{{Intent}}","status":0,"revision":null,"acceptedAt":"2026-11-28T10:00:00Z","terminalAt":null}""",
            HttpStatusCode.OK));
        var sut = new CatalogGalleryOperationsApiClient(client);

        // Act
        var outcome = await sut.ReadDiagnostics(Guid.Parse(Tour), 7, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
        outcome.Message.ShouldBe("Catalog Gallery response contained invalid placement metadata.");
    }
}
