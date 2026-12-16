using SharedKernel.ContentRights;
using ViajantesTurismo.Catalog.Application.Gallery;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Domain.PublicContent;
using ViajantesTurismo.Catalog.Application.Tests.Unit.Media;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Gallery;

public sealed class CatalogGalleryProjectionTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(CatalogGalleryProjection.MaxPhotos + 1)]
    public void An_empty_or_oversized_album_is_unavailable(int count)
    {
        // Arrange
        var ids = Enumerable.Range(0, count).Select(_ => Guid.CreateVersion7()).ToArray();

        // Act
        var album = CatalogGalleryProjection.PublishedAlbum(Guid.CreateVersion7(), "Camino Norte", "camino-norte",
            ids, null, PublicContentCultures.EnglishUnitedStates);

        // Assert
        album.ShouldBeNull();
    }

    [Fact]
    public void A_maximum_size_album_keeps_existing_photo_order_and_uses_the_first_as_cover()
    {
        // Arrange
        var tourId = Guid.CreateVersion7();
        var ids = Enumerable.Range(0, CatalogGalleryProjection.MaxPhotos).Select(_ => Guid.CreateVersion7()).ToArray();

        // Act
        var album = CatalogGalleryProjection.PublishedAlbum(tourId, "Camino Norte", "camino-norte",
            ids, null, PublicContentCultures.PortugueseBrazil);

        // Assert
        album.ShouldNotBeNull();
        album.RelatedId.ShouldBe(tourId);
        album.Culture.ShouldBe(PublicContentCultures.EnglishUnitedStates);
        album.CoverId.ShouldBe(ids[0]);
        album.PhotoIds.ShouldBe(ids);
    }

    [Fact]
    public void A_chosen_cover_that_is_unavailable_in_this_culture_falls_back_to_the_first_eligible_photo()
    {
        // Arrange
        var first = Guid.CreateVersion7();
        var next = Guid.CreateVersion7();
        var unavailableCover = Guid.CreateVersion7();

        // Act
        var album = CatalogGalleryProjection.PublishedAlbum(Guid.CreateVersion7(), "Camino Norte", "camino-norte",
            [first, next], unavailableCover, PublicContentCultures.PortugueseBrazil);

        // Assert
        var published = album.ShouldNotBeNull();
        published.CoverId.ShouldBe(first);
        published.PhotoIds.ShouldBe([first, next]);
    }

    [Fact]
    public void A_chosen_cover_that_belongs_to_the_album_is_kept()
    {
        // Arrange
        var first = Guid.CreateVersion7();
        var chosen = Guid.CreateVersion7();

        // Act
        var album = CatalogGalleryProjection.PublishedAlbum(Guid.CreateVersion7(), "Camino Norte", "camino-norte",
            [first, chosen], chosen, PublicContentCultures.EnglishUnitedStates);

        // Assert
        var published = album.ShouldNotBeNull();
        published.CoverId.ShouldBe(chosen);
        published.PhotoIds.ShouldBe([first, chosen]);
    }

    [Fact]
    public void A_photo_is_mapped_with_its_album_placement_and_its_renditions_from_narrowest_to_widest()
    {
        // Arrange
        var tourId = Guid.CreateVersion7();
        var image = PublicMediaImageTestFactory.CreateImageWithVariants(tourId, Guid.CreateVersion7(), MediaImageProcessingStatus.Ready,
        [
            new MediaImageResponsiveVariant("media/one-1280.webp", 1280, 853, "image/webp", 4096),
            new MediaImageResponsiveVariant("media/one-640.jpg", 640, 427, "image/jpeg", 1024)
        ]);

        // Act
        var photo = CatalogGalleryProjection.MapPhoto(image, PublicContentCultures.EnglishUnitedStates, 2, isCover: true, credit: null);

        // Assert
        var mapped = photo.ShouldNotBeNull();
        mapped.Id.ShouldBe(image.Id);
        mapped.SortOrder.ShouldBe(2);
        mapped.IsCover.ShouldBeTrue();
        mapped.AltText.ShouldBe("Cyclists in the mountains");
        mapped.IsDecorative.ShouldBeFalse();
        mapped.Caption.ShouldBeNull();
        mapped.TextLanguage.ShouldBeNull();
        mapped.Credit.ShouldBeNull();
        mapped.ResponsiveVariants.Select(variant => variant.Width).ShouldBe([640, 1280]);
        var widest = mapped.ResponsiveVariants[1];
        widest.Height.ShouldBe(853);
        widest.ContentType.ShouldBe("image/webp");
        widest.FileSizeBytes.ShouldBe(4096);
    }

    [Fact]
    public void A_photo_without_a_translation_is_shown_with_the_default_language_text_and_names_that_language()
    {
        // Arrange
        var tourId = Guid.CreateVersion7();
        var image = PublicMediaImageTestFactory.CreateImage(tourId);

        // Act
        var photo = CatalogGalleryProjection.MapPhoto(image, PublicContentCultures.PortugueseBrazil, 3, isCover: false, credit: null);

        // Assert
        var mapped = photo.ShouldNotBeNull();
        mapped.AltText.ShouldBe("Cyclists in the mountains");
        mapped.TextLanguage.ShouldBe(PublicContentCultures.EnglishUnitedStates.Value);
        mapped.SortOrder.ShouldBe(3);
        mapped.IsCover.ShouldBeFalse();
    }

    [Fact]
    public void A_photo_that_is_not_ready_for_the_public_is_left_out()
    {
        // Arrange
        var image = PublicMediaImageTestFactory.CreatePendingImage(Guid.CreateVersion7(), 2048);

        // Act
        var photo = CatalogGalleryProjection.MapPhoto(image, PublicContentCultures.EnglishUnitedStates, 0, isCover: true, credit: null);

        // Assert
        photo.ShouldBeNull();
    }

    [Fact]
    public void A_photo_carries_only_the_published_credit_recorded_for_it()
    {
        // Arrange
        var tourId = Guid.CreateVersion7();
        var image = PublicMediaImageTestFactory.CreateImage(tourId);
        var own = ContentCredit.Record(image.Id, PhotoCreditTestData.Fields()).Value;
        own.Approve().IsSuccess.ShouldBeTrue();
        own.Publish().IsSuccess.ShouldBeTrue();
        var foreign = PhotoCreditTestData.Published(PhotoCreditTestData.Fields());
        var unpublished = ContentCredit.Record(image.Id, PhotoCreditTestData.Fields()).Value;

        // Act
        var credited = CatalogGalleryProjection.MapPhoto(image, PublicContentCultures.EnglishUnitedStates, 0, isCover: true, own);
        var withForeignCredit = CatalogGalleryProjection.MapPhoto(image, PublicContentCultures.EnglishUnitedStates, 0, isCover: true, foreign);
        var withUnpublishedCredit = CatalogGalleryProjection.MapPhoto(image, PublicContentCultures.EnglishUnitedStates, 0, isCover: true, unpublished);

        // Assert
        var credit = credited.ShouldNotBeNull().Credit.ShouldNotBeNull();
        credit.CreatorName.ShouldBe("Ana Silva");
        credit.License.ShouldBe(CatalogPhotoCreditLicense.CcBy);
        withForeignCredit.ShouldNotBeNull().Credit.ShouldBeNull();
        withUnpublishedCredit.ShouldNotBeNull().Credit.ShouldBeNull();
    }
}
