namespace ViajantesTurismo.Public.Web.Tests.Components.Shared;

[TestScope(TestScope.Unit)]
public sealed class TourImageRenditionRouteTests
{
    [Fact]
    public void A_rendition_address_needs_the_public_media_route()
    {
        // Arrange
        var variant = new CatalogMediaImageVariantDto { Width = 640, Height = 427, ContentType = "image/jpeg", FileSizeBytes = 1 };
        Action buildPath = () => _ = PublicMediaComponentTestsHelpers.PathWithoutMediaRoute(Guid.CreateVersion7(), variant);

        // Act
        var exception = buildPath.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("The public media rendition route is not available.");
    }
}
