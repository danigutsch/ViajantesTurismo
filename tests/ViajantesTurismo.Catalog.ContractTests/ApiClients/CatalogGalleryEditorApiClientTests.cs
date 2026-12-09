using System.Net;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using SharedKernel.Testing.Contracts;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Contracts.Http;

namespace ViajantesTurismo.Catalog.ContractTests.ApiClients;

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
        HttpMethod? method = null;
        string? path = null;
        using var client = ContractHttpClientTestHelper.CreateClient(request =>
        {
            method = request.Method;
            path = request.RequestUri?.PathAndQuery;
            return ContractHttpClientTestHelper.JsonResponse($$"""
                {"streamVersion":4,"projectedStreamVersion":3,"acceptedPlacementSequence":7,"resolvedPlacementSequence":6,
                 "photoIds":["{{Photo}}"],"coverId":"{{Photo}}","isRetired":false,"canEditGallery":true,
                 "maximumPhotoCount":24,"outcome":null}
                """);
        });
        var sut = new CatalogGalleryEditorApiClient(client);

        // Act
        var outcome = await sut.GetState(Guid.Parse(Tour), placementSequence, TestContext.Current.CancellationToken);

        // Assert
        method.ShouldBe(HttpMethod.Get);
        path.ShouldBe(expectedPath);
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var state = outcome.Value.ShouldNotBeNull();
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
        using var client = ContractHttpClientTestHelper.CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var sut = new CatalogGalleryEditorApiClient(client);

        // Act
        var outcome = await sut.GetState(Guid.Parse(Tour), null, TestContext.Current.CancellationToken);

        // Assert
        outcome.Kind.ShouldBe(HttpOutcomeKind.NotFound);
        outcome.Value.ShouldBeNull();
    }

    [Fact]
    public async Task SearchPhotos_posts_the_query_and_reads_the_matching_total()
    {
        // Arrange
        HttpMethod? method = null;
        string? path = null;
        var body = string.Empty;
        using var client = ContractHttpClientTestHelper.CreateClient(request =>
        {
            method = request.Method;
            path = request.RequestUri?.PathAndQuery;
            body = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult() ?? string.Empty;
            return ContractHttpClientTestHelper.JsonResponse("""{"items":[],"total":0}""");
        });
        var sut = new CatalogGalleryEditorApiClient(client);
        var request = new CatalogGalleryPhotoOptionsRequest("mountain", 12, [Guid.Parse(Photo)]);

        // Act
        var outcome = await sut.SearchPhotos(Guid.Parse(Tour), request, TestContext.Current.CancellationToken);

        // Assert
        method.ShouldBe(HttpMethod.Post);
        path.ShouldBe($"/api/v1/catalog/tours/{Tour}/gallery-editor/options");
        body.ShouldContain("\"query\":\"mountain\"", StringComparison.Ordinal);
        body.ShouldContain("\"limit\":12", StringComparison.Ordinal);
        body.ShouldContain($"\"includedPhotoIds\":[\"{Photo}\"]", StringComparison.Ordinal);
        outcome.Kind.ShouldBe(HttpOutcomeKind.Succeeded);
        var options = outcome.Value.ShouldNotBeNull();
        options.Total.ShouldBe(0);
        options.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task SearchPhotos_rejects_a_missing_request_before_sending()
    {
        // Arrange
        var requestCount = 0;
        using var client = ContractHttpClientTestHelper.CreateClient(_ =>
        {
            requestCount++;
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var sut = new CatalogGalleryEditorApiClient(client);

        // Act
        Func<Task> action = async () => await sut.SearchPhotos(Guid.Parse(Tour), null!, TestContext.Current.CancellationToken);

        // Assert
        await action.ShouldThrow<ArgumentNullException>();
        requestCount.ShouldBe(0);
    }

    [Theory]
    [InlineData(HttpStatusCode.NoContent, HttpOutcomeKind.Succeeded)]
    [InlineData(HttpStatusCode.Forbidden, HttpOutcomeKind.Forbidden)]
    public async Task Initialize_posts_to_the_initialize_route_without_a_body(HttpStatusCode status, HttpOutcomeKind expected)
    {
        // Arrange
        HttpMethod? method = null;
        string? path = null;
        var hasContent = true;
        using var client = ContractHttpClientTestHelper.CreateClient(request =>
        {
            method = request.Method;
            path = request.RequestUri?.PathAndQuery;
            hasContent = request.Content is not null;
            return new HttpResponseMessage(status);
        });
        var sut = new CatalogGalleryEditorApiClient(client);

        // Act
        var outcome = await sut.Initialize(Guid.Parse(Tour), TestContext.Current.CancellationToken);

        // Assert
        method.ShouldBe(HttpMethod.Post);
        path.ShouldBe($"/api/v1/catalog/tours/{Tour}/gallery-editor/initialize");
        hasContent.ShouldBeFalse();
        outcome.Kind.ShouldBe(expected);
        outcome.StatusCode.ShouldBe(status);
    }

    [Theory]
    [InlineData(HttpStatusCode.Accepted, HttpOutcomeKind.Succeeded)]
    [InlineData(HttpStatusCode.NotFound, HttpOutcomeKind.NotFound)]
    public async Task QueuePlacement_puts_the_requested_gallery_on_the_editor_route(HttpStatusCode status, HttpOutcomeKind expected)
    {
        // Arrange
        HttpMethod? method = null;
        string? path = null;
        var body = string.Empty;
        using var client = ContractHttpClientTestHelper.CreateClient(request =>
        {
            method = request.Method;
            path = request.RequestUri?.PathAndQuery;
            body = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult() ?? string.Empty;
            return new HttpResponseMessage(status);
        });
        var sut = new CatalogGalleryEditorApiClient(client);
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
        method.ShouldBe(HttpMethod.Put);
        path.ShouldBe($"/api/v1/catalog/tours/{Tour}/gallery-editor");
        body.ShouldContain("\"streamVersion\":4", StringComparison.Ordinal);
        body.ShouldContain("\"acceptedPlacementSequence\":7", StringComparison.Ordinal);
        body.ShouldContain($"\"photoIds\":[\"{Photo}\"]", StringComparison.Ordinal);
        body.ShouldContain($"\"coverId\":\"{Photo}\"", StringComparison.Ordinal);
        outcome.Kind.ShouldBe(expected);
        outcome.StatusCode.ShouldBe(status);
    }

    [Fact]
    public async Task QueuePlacement_rejects_a_missing_request_before_sending()
    {
        // Arrange
        var requestCount = 0;
        using var client = ContractHttpClientTestHelper.CreateClient(_ =>
        {
            requestCount++;
            return new HttpResponseMessage(HttpStatusCode.Accepted);
        });
        var sut = new CatalogGalleryEditorApiClient(client);

        // Act
        Func<Task> action = async () => await sut.QueuePlacement(Guid.Parse(Tour), null!, TestContext.Current.CancellationToken);

        // Assert
        await action.ShouldThrow<ArgumentNullException>();
        requestCount.ShouldBe(0);
    }
}
