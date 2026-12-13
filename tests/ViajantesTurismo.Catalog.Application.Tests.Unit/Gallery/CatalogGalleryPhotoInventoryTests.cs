using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Application.Gallery;
using ViajantesTurismo.Catalog.Domain.PublicContent;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Gallery;

/// <summary>Verifies which linked photos a tour gallery may reference and publish.</summary>
[Trait(TestTraitNames.AreaName, TestAreas.Catalog)]
public sealed class CatalogGalleryPhotoInventoryTests
{
    [Fact]
    public void A_ready_photo_exists_and_is_eligible_while_a_pending_photo_only_exists()
    {
        // Arrange
        var ready = PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7());
        var pending = PublicMediaImageTestFactory.CreatePendingImage(Guid.CreateVersion7(), 2048);
        var unknown = Guid.CreateVersion7();
        var inventory = new CatalogGalleryPhotoInventory([ready, pending]);
        var culture = PublicContentCultures.EnglishUnitedStates;

        // Act
        var readyExists = inventory.Exists(ready.Id);
        var readyEligible = inventory.IsEligible(ready.Id, culture);
        var pendingExists = inventory.Exists(pending.Id);
        var pendingEligible = inventory.IsEligible(pending.Id, culture);
        var unknownExists = inventory.Exists(unknown);
        var unknownEligible = inventory.IsEligible(unknown, culture);

        // Assert
        readyExists.ShouldBeTrue();
        readyEligible.ShouldBeTrue();
        pendingExists.ShouldBeTrue();
        pendingEligible.ShouldBeFalse();
        unknownExists.ShouldBeFalse();
        unknownEligible.ShouldBeFalse();
    }
}
