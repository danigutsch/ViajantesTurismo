using System.Net;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Contracts.Http;

namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

/// <summary>Verifies the Catalog gallery editor HTTP contract.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.ContractCategory)]
public sealed class CatalogGalleryEditorApiClientTests
{
    private const string Tour = "11111111-1111-1111-1111-111111111111";
    private const string Photo = "33333333-3333-3333-3333-333333333333";

    [Theory]
    [InlineData(null, "/api/v1/catalog/tours/11111111-1111-1111-1111-111111111111/gallery-editor")]
    [InlineData(7L, "/api/v1/catalog/tours/11111111-1111-1111-1111-111111111111/gallery-editor?placementSequence=7")]
    public async Task GetState_reads_the_editor_state_for_the_optional_placement_sequence(long? placementSequence, string expectedPath)
    {
        // Arrange
        using var api = RecordedApi.Replying($$"""
            {"streamVersion":4,"projectedStreamVersion":3,"acceptedPlacementSequence":7,"resolvedPlacementSequence":6,
             "photoIds":["{{Photo}}"],"coverId":"{{Photo}}","isRetired":false,"canEditGallery":true,
             "maximumPhotoCount":24,"outcome":null}
            """);
        var sut = new CatalogGalleryEditorApiClient(api.Client);

        // Act
        var outcome = await sut.GetState(Guid.Parse(Tour), placementSequence, TestContext.Current.CancellationToken);

        // Assert
        api.Request.ShouldBe($"GET {expectedPath}");
        var state = outcome.ShouldSucceed();
        state.StreamVersion.ShouldBe(4);
        state.AcceptedPlacementSequence.ShouldBe(7);
        state.PhotoIds.ShouldNotBeNull().ShouldHaveSingleItem().ShouldBe(Guid.Parse(Photo));
        state.CoverId.ShouldBe(Guid.Parse(Photo));
        state.CanEditGallery.ShouldBeTrue();
    }

    [Fact]
    public async Task GetState_returns_not_found_when_the_tour_has_no_gallery_editor()
    {
        // Arrange
        using var api = RecordedApi.Replying(HttpStatusCode.NotFound);
        var sut = new CatalogGalleryEditorApiClient(api.Client);

        // Act
        var outcome = await sut.GetState(Guid.Parse(Tour), null, TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldHaveNoValue(HttpOutcomeKind.NotFound);
    }

    [Fact]
    public async Task SearchPhotos_posts_the_query_and_reads_the_matching_total()
    {
        // Arrange
        using var api = RecordedApi.Replying("""{"items":[],"total":0}""");
        var sut = new CatalogGalleryEditorApiClient(api.Client);
        var request = new CatalogGalleryPhotoOptionsRequest("mountain", 12, [Guid.Parse(Photo)]);

        // Act
        var outcome = await sut.SearchPhotos(Guid.Parse(Tour), request, TestContext.Current.CancellationToken);

        // Assert
        api.Request.ShouldBe($"POST /api/v1/catalog/tours/{Tour}/gallery-editor/options");
        api.Body.ShouldContain("\"query\":\"mountain\"", StringComparison.Ordinal);
        api.Body.ShouldContain("\"limit\":12", StringComparison.Ordinal);
        api.Body.ShouldContain($"\"includedPhotoIds\":[\"{Photo}\"]", StringComparison.Ordinal);
        var options = outcome.ShouldSucceed();
        options.Total.ShouldBe(0);
        options.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task SearchPhotos_rejects_a_missing_request_before_sending()
    {
        // Arrange
        using var api = RecordedApi.Replying(HttpStatusCode.OK);
        var sut = new CatalogGalleryEditorApiClient(api.Client);

        // Act
        Func<Task> action = async () => await sut.SearchPhotos(Guid.Parse(Tour), null!, TestContext.Current.CancellationToken);

        // Assert
        await action.ShouldThrow<ArgumentNullException>();
        api.Requests.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(HttpStatusCode.Accepted, HttpOutcomeKind.Succeeded)]
    [InlineData(HttpStatusCode.NotFound, HttpOutcomeKind.NotFound)]
    public async Task QueuePlacement_puts_the_requested_gallery_on_the_editor_route(HttpStatusCode status, HttpOutcomeKind expected)
    {
        // Arrange
        using var api = RecordedApi.Replying(status);
        var sut = new CatalogGalleryEditorApiClient(api.Client);
        var request = new QueueCatalogGalleryPlacementRequest
        {
            StreamVersion = 4,
            AcceptedPlacementSequence = 7,
            PhotoIds = [Guid.Parse(Photo)],
            CoverId = Guid.Parse(Photo)
        };

        // Act
        var outcome = await sut.QueuePlacement(Guid.Parse(Tour), request, TestContext.Current.CancellationToken);

        // Assert
        api.Request.ShouldBe($"PUT /api/v1/catalog/tours/{Tour}/gallery-editor");
        api.Body.ShouldContain("\"streamVersion\":4", StringComparison.Ordinal);
        api.Body.ShouldContain("\"acceptedPlacementSequence\":7", StringComparison.Ordinal);
        api.Body.ShouldContain($"\"photoIds\":[\"{Photo}\"]", StringComparison.Ordinal);
        api.Body.ShouldContain($"\"coverId\":\"{Photo}\"", StringComparison.Ordinal);
        outcome.Kind.ShouldBe(expected);
        outcome.StatusCode.ShouldBe(status);
    }

    [Fact]
    public async Task QueuePlacement_rejects_a_missing_request_before_sending()
    {
        // Arrange
        using var api = RecordedApi.Replying(HttpStatusCode.Accepted);
        var sut = new CatalogGalleryEditorApiClient(api.Client);

        // Act
        Func<Task> action = async () => await sut.QueuePlacement(Guid.Parse(Tour), null!, TestContext.Current.CancellationToken);

        // Assert
        await action.ShouldThrow<ArgumentNullException>();
        api.Requests.ShouldBeEmpty();
    }
}
