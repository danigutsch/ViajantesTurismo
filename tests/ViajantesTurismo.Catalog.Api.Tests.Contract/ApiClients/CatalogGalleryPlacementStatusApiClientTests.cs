using SharedKernel.HttpClients;
using SharedKernel.Testing;
using SharedKernel.Testing.Contracts;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Contracts.Http;

namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

/// <summary>Verifies the Catalog Gallery placement status HTTP contract.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.ContractCategory)]
public sealed class CatalogGalleryPlacementStatusApiClientTests
{
    private const string Tour = "11111111-2222-3333-4444-555555555555";
    private const string OtherTour = "99999999-2222-3333-4444-555555555555";
    private const string Intent = "0190f7a4-5c2e-7d11-8a3b-4c5d6e7f8091";
    private const string Empty = "00000000-0000-0000-0000-000000000000";

    [Fact]
    public async Task Read_uses_the_placement_route_for_the_requested_tour_and_sequence()
    {
        // Arrange
        HttpMethod? method = null;
        string? path = null;
        const string body = $$"""
            {"catalogTourId":"{{Tour}}","sequence":7,"intentId":"{{Intent}}","status":1,
             "revision":null,"acceptedAt":"2026-11-28T10:00:00Z","terminalAt":null}
            """;
        using var client = ContractHttpClientTestHelper.CreateClient(request =>
        {
            method = request.Method;
            path = request.RequestUri?.PathAndQuery;
            return ContractHttpClientTestHelper.JsonResponse(body);
        });
        var sut = new CatalogGalleryOperationsApiClient(client);

        // Act
        var outcome = await sut.Read(Guid.Parse(Tour), 7, TestContext.Current.CancellationToken);

        // Assert
        method.ShouldBe(HttpMethod.Get);
        path.ShouldBe($"/api/v1/catalog/operations/gallery/{Tour}/placements/7");
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var placement = outcome.Value.ShouldNotBeNull();
        placement.IntentId.ShouldBe(Guid.Parse(Intent));
        placement.Status.ShouldBe(CatalogGalleryPlacementStatusDto.Applied);
    }

    [Theory]
    [InlineData(OtherTour, 7, Intent, 0)]
    [InlineData(Tour, 8, Intent, 0)]
    [InlineData(Empty, 7, Intent, 0)]
    [InlineData(Tour, 0, Intent, 0)]
    [InlineData(Tour, 7, Empty, 0)]
    [InlineData(Tour, 7, Intent, 99)]
    public async Task Read_rejects_a_placement_that_is_invalid_or_not_the_requested_one(string tour, long sequence, string intent, int status)
    {
        // Arrange
        var body = FormattableString.Invariant($$"""
            {"catalogTourId":"{{tour}}","sequence":{{sequence}},"intentId":"{{intent}}","status":{{status}},
             "revision":null,"acceptedAt":"2026-11-28T10:00:00Z","terminalAt":null}
            """);
        using var client = ContractHttpClientTestHelper.CreateClient(_ => ContractHttpClientTestHelper.JsonResponse(body));
        var sut = new CatalogGalleryOperationsApiClient(client);

        // Act
        var outcome = await sut.Read(Guid.Parse(Tour), 7, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.MalformedBody);
        outcome.Message.ShouldBe("Catalog Gallery response contained invalid placement metadata.");
        outcome.Value.ShouldBeNull();
    }
}
