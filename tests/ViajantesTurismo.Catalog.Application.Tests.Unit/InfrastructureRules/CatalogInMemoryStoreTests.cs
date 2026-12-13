using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Domain.PublicContent;
using ViajantesTurismo.Catalog.Domain.Tours;
using ViajantesTurismo.Catalog.Infrastructure.Media;
using ViajantesTurismo.Catalog.Infrastructure.PublicContent;
using ViajantesTurismo.Catalog.Infrastructure.Tours;
using ViajantesTurismo.Catalog.Application.Tests.Unit.PublicContent;
using ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.InfrastructureRules;

/// <summary>Verifies Catalog store answers that the in-memory provider can evaluate.</summary>
public sealed class CatalogInMemoryStoreTests
{
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task Public_content_lookup_by_an_invalid_key_finds_nothing(string key)
    {
        // Arrange
        await using var dbContext = EfPublicContentStoreTestDbContextFactory.Create();
        var store = new EfPublicContentStore(dbContext);
        await store.SaveContent(EditablePublicContentTestFactory.CreateContent(requiresHumanReview: false), TestContext.Current.CancellationToken);

        // Act
        var content = await store.GetContent(key, TestContext.Current.CancellationToken);

        // Assert
        content.ShouldBeNull();
    }

    [Fact]
    public async Task Image_count_includes_only_images_linked_to_the_tour()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var dbContext = EfPublicContentStoreTestDbContextFactory.Create();
        var store = new EfPublicMediaImageStore(dbContext);
        var tourId = Guid.CreateVersion7();
        await store.Upsert(PublicMediaImageTestFactory.CreateImage(tourId, 0, true), GalleryEditPermit.Unrestricted, ct);
        await store.Upsert(PublicMediaImageTestFactory.CreateImage(tourId, 1, false), GalleryEditPermit.Unrestricted, ct);
        await store.Upsert(PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7(), 0, true), GalleryEditPermit.Unrestricted, ct);

        // Act
        var count = await store.CountByTour(tourId, ct);

        // Assert
        count.ShouldBe(2);
    }

    [Fact]
    public async Task Images_are_grouped_by_requested_tour_with_the_cover_first()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var dbContext = EfPublicContentStoreTestDbContextFactory.Create();
        var store = new EfPublicMediaImageStore(dbContext);
        var tourId = Guid.CreateVersion7();
        var emptyTourId = Guid.CreateVersion7();
        var second = PublicMediaImageTestFactory.CreateImage(tourId, 0, false);
        var cover = PublicMediaImageTestFactory.CreateImage(tourId, 5, true);
        var unrelated = PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7(), 0, true);
        await store.Upsert(second, GalleryEditPermit.Unrestricted, ct);
        await store.Upsert(cover, GalleryEditPermit.Unrestricted, ct);
        await store.Upsert(unrelated, GalleryEditPermit.Unrestricted, ct);
        dbContext.ChangeTracker.Clear();

        // Act
        var imagesByTour = await store.ListByTours([tourId, emptyTourId, tourId, Guid.Empty], ct);

        // Assert
        imagesByTour.Count.ShouldBe(2);
        imagesByTour[tourId].Select(image => image.Id).ShouldBe([cover.Id, second.Id]);
        imagesByTour[emptyTourId].ShouldBeEmpty();
    }

    [Fact]
    public async Task Listing_images_for_no_real_tour_returns_no_groups()
    {
        // Arrange
        await using var dbContext = EfPublicContentStoreTestDbContextFactory.Create();
        var store = new EfPublicMediaImageStore(dbContext);

        // Act
        var imagesByTour = await store.ListByTours([Guid.Empty], TestContext.Current.CancellationToken);

        // Assert
        imagesByTour.ShouldBeEmpty();
    }

    [Fact]
    public async Task Publication_status_of_an_unknown_tour_is_not_projected()
    {
        // Arrange
        await using var dbContext = EfPublicContentStoreTestDbContextFactory.Create();
        var store = new EfCatalogTourReadModelStore(dbContext);

        // Act
        var projected = await store.SetPublicationStatus(
            Guid.CreateVersion7(), true, 2, 2, TimeProvider.System.GetUtcNow(), TestContext.Current.CancellationToken);

        // Assert
        projected.ShouldBeNull();
    }

    [Fact]
    public async Task Published_tour_lookup_by_a_slug_that_cannot_be_normalized_finds_nothing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var dbContext = EfPublicContentStoreTestDbContextFactory.Create();
        var store = new EfCatalogTourReadModelStore(dbContext);
        await store.UpsertDraft(EfCatalogTourReadModelStoreTestsHelpers.CreateTour(Guid.CreateVersion7(), "Andes", "andes", true), ct);

        // Act
        var tour = await store.GetPublishedTourBySlug("!!!", ct);

        // Assert
        tour.ShouldBeNull();
    }

    [Fact]
    public async Task Gallery_album_lookup_by_a_slug_that_cannot_be_normalized_finds_nothing()
    {
        // Arrange
        await using var dbContext = EfPublicContentStoreTestDbContextFactory.Create();
        var store = new EfCatalogGalleryReadStore(dbContext);

        // Act
        var album = await store.GetAlbum("!!!", PublicContentCultures.EnglishUnitedStates, null, TestContext.Current.CancellationToken);

        // Assert
        album.ShouldBeNull();
    }

    [Fact]
    public async Task Photo_options_for_an_unknown_tour_are_absent()
    {
        // Arrange
        await using var dbContext = EfPublicContentStoreTestDbContextFactory.Create();
        var query = new EfCatalogGalleryPhotoOptionsQuery(dbContext);

        // Act
        var options = await query.Search(Guid.CreateVersion7(), new CatalogGalleryPhotoOptionsRequest(null), TestContext.Current.CancellationToken);

        // Assert
        options.ShouldBeNull();
    }

    [Fact]
    public async Task Photo_options_searched_by_photo_ID_return_that_photo_with_a_shortened_label()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var dbContext = EfPublicContentStoreTestDbContextFactory.Create();
        var tourId = Guid.CreateVersion7();
        await new EfCatalogTourReadModelStore(dbContext).UpsertDraft(EfCatalogTourReadModelStoreTestsHelpers.CreateTour(tourId, "Andes"), ct);
        var images = new EfPublicMediaImageStore(dbContext);
        var longAltText = new string('a', 79) + "\U0001F6B4 riders";
        var wanted = PublicMediaImageTestFactory.CreateImage(tourId, 0, true, altText: longAltText);
        await images.Upsert(wanted, GalleryEditPermit.Unrestricted, ct);
        await images.Upsert(PublicMediaImageTestFactory.CreateImage(tourId, 1, false), GalleryEditPermit.Unrestricted, ct);
        var query = new EfCatalogGalleryPhotoOptionsQuery(dbContext);

        // Act
        var options = await query.Search(tourId, new CatalogGalleryPhotoOptionsRequest(wanted.Id.ToString("D")), ct);

        // Assert
        var option = options.ShouldNotBeNull().Items.ShouldHaveSingleItem();
        option.Id.ShouldBe(wanted.Id);
        option.Label.ShouldBe(new string('a', 79) + "…");
        option.PreviewWidth.ShouldBe(640);
        option.PreviewContentType.ShouldBe("image/jpeg");
    }

    [Fact]
    public async Task Retirement_with_a_different_marker_than_the_recorded_one_is_refused()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var dbContext = EfPublicContentStoreTestDbContextFactory.Create();
        var outbox = new CapturingIntegrationEventOutbox();
        var store = new EfCatalogTourRetirementStore(dbContext, outbox, TimeProvider.System);
        var recorded = new CatalogTourRetired(Guid.CreateVersion7(), Guid.CreateVersion7());
        await store.Withdraw(recorded, ct);

        // Act
        Func<Task> withdrawAgain = async () => await store.Withdraw(recorded with { RetirementId = Guid.CreateVersion7() }, ct);

        // Assert
        var exception = await withdrawAgain.ShouldThrow<InvalidOperationException>();
        exception.Message.ShouldBe("The Catalog tour already has a different retirement marker.");
        dbContext.CatalogTourRetirements.ShouldHaveSingleItem().RetirementId.ShouldBe(recorded.RetirementId);
    }
}
