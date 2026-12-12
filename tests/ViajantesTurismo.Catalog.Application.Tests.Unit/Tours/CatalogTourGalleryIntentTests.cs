using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Domain.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

/// <summary>Verifies the ordering and replay rules of gallery placement intents on a Catalog tour.</summary>
[Trait(TestTraitNames.AreaName, TestAreas.Catalog)]
public sealed class CatalogTourGalleryIntentTests
{
    [Fact]
    public void A_gallery_intent_that_skips_a_sequence_is_refused_until_the_preceding_one_is_applied()
    {
        // Arrange
        var tour = CatalogTour.CreateDraft(Guid.CreateVersion7(), Guid.CreateVersion7(), "andes-2026", "Andes 2026", Guid.CreateVersion7());
        tour.ClearUncommittedEvents();
        var photo = Guid.CreateVersion7();

        // Act
        var skipped = tour.ApplyGalleryIntent([photo], photo, new TestGalleryPhotoInventory([photo]), Guid.CreateVersion7(), 2);

        // Assert
        skipped.Status.ShouldBe(ResultStatus.Conflict);
        skipped.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("The preceding gallery placement intent is still pending.");
        tour.GalleryIntentSequence.ShouldBe(0);
        tour.GalleryPhotoIds.ShouldBeEmpty();
        tour.GetUncommittedEvents().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void A_queued_intent_is_rejected_only_for_a_published_tour_when_publishing_is_not_allowed(bool canPublish, bool published)
    {
        // Arrange
        var tour = CatalogTour.CreateDraft(Guid.CreateVersion7(), Guid.CreateVersion7(), "andes-2026", "Andes 2026", Guid.CreateVersion7());
        if (published)
        {
            tour.ChangePresentation(tour.Title, tour.Slug, "Ride the Andes.", "", "", "", "").IsSuccess.ShouldBeTrue();
            tour.Publish().IsSuccess.ShouldBeTrue();
        }

        tour.ClearUncommittedEvents();

        // Act
        var rejected = tour.RejectGalleryIntentAfterPublication(canPublish, Guid.CreateVersion7(), 1);

        // Assert
        rejected.ShouldBeFalse();
        tour.GalleryIntentSequence.ShouldBe(0);
        tour.GetUncommittedEvents().ShouldBeEmpty();
    }

    [Fact]
    public void Rejecting_a_draft_only_intent_on_a_published_tour_records_it_and_advances_the_sequence()
    {
        // Arrange
        var tour = CatalogTour.CreateDraft(Guid.CreateVersion7(), Guid.CreateVersion7(), "andes-2026", "Andes 2026", Guid.CreateVersion7());
        tour.ChangePresentation(tour.Title, tour.Slug, "Ride the Andes.", "", "", "", "").IsSuccess.ShouldBeTrue();
        tour.Publish().IsSuccess.ShouldBeTrue();
        tour.ClearUncommittedEvents();
        var intent = Guid.CreateVersion7();

        // Act
        var rejected = tour.RejectGalleryIntentAfterPublication(canPublish: false, intent, 1);

        // Assert
        rejected.ShouldBeTrue();
        var recorded = tour.GetUncommittedEvents().ShouldHaveSingleItem().ShouldBeOfType<CatalogTourGalleryIntentRejected>();
        recorded.ShouldBe(new CatalogTourGalleryIntentRejected(tour.Id, intent, 1));
        tour.GalleryIntentSequence.ShouldBe(1);
        tour.IsPublished.ShouldBeTrue();
    }

    [Fact]
    public void A_new_tour_starts_with_an_empty_authored_gallery()
    {
        // Arrange
        var tour = CatalogTour.CreateDraft(Guid.CreateVersion7(), Guid.CreateVersion7(), "andes-2026", "Andes 2026", Guid.CreateVersion7());

        // Act
        var photos = tour.GalleryPhotoIds;

        // Assert
        photos.ShouldNotBeNull().ShouldBeEmpty();
        tour.GalleryCoverId.ShouldBeNull();
    }

    [Fact]
    public void The_first_upload_of_a_new_tour_starts_its_gallery()
    {
        // Arrange
        var tour = CatalogTour.CreateDraft(Guid.CreateVersion7(), Guid.CreateVersion7(), "andes-2026", "Andes 2026", Guid.CreateVersion7());
        tour.ClearUncommittedEvents();
        var photo = Guid.CreateVersion7();

        // Act
        var applied = tour.ApplyGalleryUpload(photo, new TestGalleryPhotoInventory([photo]), Guid.CreateVersion7(), 1);

        // Assert
        applied.IsSuccess.ShouldBeTrue();
        tour.GalleryPhotoIds.ShouldBe([photo]);
        tour.GalleryIntentSequence.ShouldBe(1);
    }

    [Fact]
    public void An_upload_is_appended_once_and_keeps_the_chosen_cover()
    {
        // Arrange
        var tour = CatalogTour.CreateDraft(Guid.CreateVersion7(), Guid.CreateVersion7(), "andes-2026", "Andes 2026", Guid.CreateVersion7());
        var cover = Guid.CreateVersion7();
        var uploaded = Guid.CreateVersion7();
        var inventory = new TestGalleryPhotoInventory([cover, uploaded]);
        tour.ChangeGallery([cover], cover, inventory).IsSuccess.ShouldBeTrue();
        tour.ClearUncommittedEvents();

        // Act
        var appended = tour.ApplyGalleryUpload(uploaded, inventory, Guid.CreateVersion7(), 1);
        var repeated = tour.ApplyGalleryUpload(uploaded, inventory, Guid.CreateVersion7(), 2);

        // Assert
        appended.IsSuccess.ShouldBeTrue();
        repeated.IsSuccess.ShouldBeTrue();
        tour.GalleryPhotoIds.ShouldNotBeNull().ShouldBe([cover, uploaded]);
        tour.GalleryCoverId.ShouldBe(cover);
        tour.GalleryIntentSequence.ShouldBe(2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gallery_placement_requires_the_photo_list_and_the_photo_inventory(bool missingPhotoIds)
    {
        // Arrange
        var tour = CatalogTour.CreateDraft(Guid.CreateVersion7(), Guid.CreateVersion7(), "andes-2026", "Andes 2026", Guid.CreateVersion7());
        tour.ClearUncommittedEvents();
        Action change = missingPhotoIds
            ? () => tour.ChangeGallery(null!, null, new TestGalleryPhotoInventory([]))
            : () => tour.ChangeGallery([], null, null!);

        // Act
        var exception = change.ShouldThrow<ArgumentNullException>();

        // Assert
        exception.ParamName.ShouldBe(missingPhotoIds ? "photoIds" : "photos");
        tour.GetUncommittedEvents().ShouldBeEmpty();
    }

    [Fact]
    public void Replay_refuses_a_gallery_snapshot_of_another_tour()
    {
        // Arrange
        var created = CatalogTour.CreateDraft(Guid.CreateVersion7(), Guid.CreateVersion7(), "andes-2026", "Andes 2026", Guid.CreateVersion7());
        var foreign = new CatalogTourGalleryChanged(Guid.CreateVersion7(), [], null);
        Action rehydrate = () => CatalogTour.Rehydrate([.. created.GetUncommittedEvents(), foreign]);

        // Act
        var exception = rehydrate.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("Catalog tour events must match the aggregate identifier.");
    }

    [Fact]
    public void Replay_refuses_a_rejected_intent_of_another_tour()
    {
        // Arrange
        var created = CatalogTour.CreateDraft(Guid.CreateVersion7(), Guid.CreateVersion7(), "andes-2026", "Andes 2026", Guid.CreateVersion7());
        var foreign = new CatalogTourGalleryIntentRejected(Guid.CreateVersion7(), Guid.CreateVersion7(), 1);
        Action rehydrate = () => CatalogTour.Rehydrate([.. created.GetUncommittedEvents(), foreign]);

        // Act
        var exception = rehydrate.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("Catalog tour events must match the aggregate identifier.");
    }

    [Fact]
    public void Replay_refuses_gallery_intents_out_of_order()
    {
        // Arrange
        var created = CatalogTour.CreateDraft(Guid.CreateVersion7(), Guid.CreateVersion7(), "andes-2026", "Andes 2026", Guid.CreateVersion7());
        var skipped = new CatalogTourGalleryChanged(created.Id, [], null, Guid.CreateVersion7(), intentSequence: 2);
        Action rehydrate = () => CatalogTour.Rehydrate([.. created.GetUncommittedEvents(), skipped]);

        // Act
        var exception = rehydrate.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("Catalog gallery intents must replay in order.");
    }
}
