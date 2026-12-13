using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

public sealed class PublicMediaImageConfigurationTests
{
    [Fact]
    public void A_tour_takes_any_number_of_images_and_finds_them_by_an_index()
    {
        // Arrange
        using var dbContext = CatalogDbContextTestFactory.Create();
        var imageEntity = dbContext.Model.FindEntityType(typeof(PublicMediaImage)).ShouldNotBeNull();

        // Act
        var tourLinks = imageEntity.FindNavigation(nameof(PublicMediaImage.TourLinks)).ShouldNotBeNull().TargetEntityType;

        // Assert
        var index = tourLinks.GetIndexes().ShouldHaveSingleItem();
        index.Properties.ShouldHaveSingleItem().Name.ShouldBe(nameof(MediaImageTourLink.CatalogTourId));
        index.IsUnique.ShouldBeFalse();
    }
}
