using System.Net;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Endpoints;

/// <summary>Verifies that the anonymous gallery hides albums for unsupported cultures and pages that do not exist.</summary>
public sealed class PublicGalleryEndpointTests
{
    [Theory]
    [InlineData("/api/v1/public/catalog/gallery/andes?culture=xx-XX")]
    [InlineData("/api/v1/public/catalog/gallery?culture=xx-XX")]
    [InlineData("/api/v1/public/catalog/gallery?page=99")]
    [InlineData("/api/v1/public/catalog/gallery/andes?page=99")]
    public async Task Gallery_is_not_found_for_an_unsupported_culture_or_a_page_beyond_the_last(string path)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: true, ct);
        await scenario.AddReadyImage(ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
    }

    [Theory]
    [InlineData("/api/v1/public/catalog/gallery")]
    [InlineData("/api/v1/public/catalog/gallery?culture=pt-BR")]
    [InlineData("/api/v1/public/catalog/gallery/andes")]
    public async Task Gallery_of_a_published_tour_with_a_reviewed_photo_is_served_without_caching(string path)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: true, ct);
        await scenario.AddReadyImage(ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.ShouldContain("andes", StringComparison.Ordinal);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
    }
}
