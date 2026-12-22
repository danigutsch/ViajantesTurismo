namespace ViajantesTurismo.Catalog.Api.Tests.Contract;

/// <summary>
/// Verifies that the streamed media delivery operations describe their binary responses.
/// </summary>
public sealed class CatalogOpenApiMediaDeliveryContractTests
{
    [Theory]
    [InlineData("public-catalog", "/api/v1/public/catalog/media/{id}/{width}/{format}")]
    [InlineData("catalog", "/api/v1/catalog/media/images/{id}/preview/{width}/{format}")]
    [Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.DriftGuardCategory)]
    [Trait(SharedKernel.Testing.TestTraitNames.SurfaceName, SharedKernel.Testing.TestTraitValues.OpenApiSurface)]
    public void Media_delivery_declares_image_media_types_and_not_found(string boundary, string path)
    {
        // Arrange
        var document = CatalogOpenApiSnapshots.CreateSnapshotSet().GetCanonicalSnapshot(boundary);
        var operation = document.ShouldHaveObject("paths").ShouldHaveObject(path).ShouldHaveObject("get");
        var responses = operation.ShouldHaveObject("responses");

        // Act
        var okMediaTypes = responses.ShouldHaveObject("200").ShouldHaveObject("content")
            .Select(item => item.Key)
            .Order(StringComparer.Ordinal)
            .ToArray();

        // Assert
        okMediaTypes.ShouldBe(["image/avif", "image/jpeg", "image/png", "image/webp"]);
        responses.ContainsKey("404").ShouldBeTrue();
    }
}
