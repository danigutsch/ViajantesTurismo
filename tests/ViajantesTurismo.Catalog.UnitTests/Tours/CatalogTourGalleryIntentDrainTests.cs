using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Contracts.IntegrationEvents.Tours;
using ViajantesTurismo.Catalog.Domain.Tours;

namespace ViajantesTurismo.Catalog.UnitTests.Tours;

/// <summary>Verifies how accepted gallery placement intents are drained into the Catalog tour stream.</summary>
[Trait(TestTraitNames.AreaName, TestAreas.Catalog)]
public sealed class CatalogTourGalleryIntentDrainTests
{
    [Fact]
    public async Task Draining_requires_a_positive_wake_sequence()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        Func<Task> drain = async () => await scenario.Service.ApplyGalleryIntents(tour.CatalogTourId, 0, ct);

        // Act
        var refused = await drain.ShouldThrow<ArgumentOutOfRangeException>();

        // Assert
        refused.ParamName.ShouldBe("throughSequence");
    }

    [Fact]
    public async Task Draining_a_placement_for_a_missing_tour_fails()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        Func<Task> drain = async () => await scenario.Service.ApplyGalleryIntents(Guid.CreateVersion7(), 1, ct);

        // Act
        var failure = await drain.ShouldThrow<InvalidOperationException>();

        // Assert
        failure.Message.ShouldBe("The Catalog tour for the placement intent is missing.");
    }

    [Fact]
    public async Task Draining_a_wake_whose_intent_is_not_committed_yet_fails_so_the_wake_is_retried()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        Func<Task> drain = async () => await scenario.Service.ApplyGalleryIntents(tour.CatalogTourId, 1, ct);

        // Act
        var failure = await drain.ShouldThrow<InvalidOperationException>();
        var stream = await scenario.Stream(tour, ct);

        // Assert
        failure.Message.ShouldBe("An earlier gallery placement intent is still pending.");
        stream.Count.ShouldBe(1);
    }

    [Fact]
    public async Task The_placement_wake_applies_every_accepted_gallery_in_order_and_records_the_wake_as_the_cause()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var first = await scenario.AddPhoto(tour.CatalogTourId, 0, isCover: false, ct);
        var second = await scenario.AddPhoto(tour.CatalogTourId, 1, isCover: false, ct);
        await scenario.Intents.Enqueue(tour.CatalogTourId, [first], first, canPublish: true, ct);
        await scenario.Intents.Enqueue(tour.CatalogTourId, [second, first], second, canPublish: true, ct);
        var latest = await scenario.Intents.GetIntent(tour.CatalogTourId, 2, ct);
        var wake = new CatalogGalleryPlacementQueuedIntegrationEvent(
            Guid.CreateVersion7(), TimeProvider.System.GetUtcNow(), tour.CatalogTourId, 2);

        // Act
        await scenario.PlacementQueued.Handle(wake, ct);
        var stream = await scenario.Stream(tour, ct);
        var projected = await scenario.ReadModel.GetTour(tour.CatalogTourId, ct);

        // Assert
        stream.Count.ShouldBe(3);
        stream[1].Data.ShouldBeOfType<CatalogTourGalleryChanged>().IntentSequence.ShouldBe(1);
        var applied = stream[2].Data.ShouldBeOfType<CatalogTourGalleryChanged>();
        applied.IntentSequence.ShouldBe(2);
        applied.IntentId.ShouldBe(latest.ShouldNotBeNull().Id);
        applied.PhotoIds.ShouldBe([second, first]);
        stream[1].CausationEventId.ShouldBe(wake.EventId);
        stream[2].CausationEventId.ShouldBe(wake.EventId);
        var tourProjection = projected.ShouldNotBeNull();
        tourProjection.GalleryPhotoIds.ShouldNotBeNull().ShouldBe([second, first]);
        tourProjection.GalleryCoverId.ShouldBe(second);
        tourProjection.StreamVersion.ShouldBe(3);
    }

    [Fact]
    public async Task Draining_an_already_applied_placement_again_stores_nothing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var photo = await scenario.AddPhoto(tour.CatalogTourId, 0, isCover: false, ct);
        await scenario.Intents.Enqueue(tour.CatalogTourId, [photo], null, canPublish: true, ct);
        await scenario.Service.ApplyGalleryIntents(tour.CatalogTourId, 1, ct);

        // Act
        await scenario.Service.ApplyGalleryIntents(tour.CatalogTourId, 1, ct);
        var stream = await scenario.Stream(tour, ct);

        // Assert
        stream.Count.ShouldBe(2);
    }

    [Fact]
    public async Task A_retired_tour_leaves_its_accepted_placements_unapplied()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var photo = await scenario.AddPhoto(tour.CatalogTourId, 0, isCover: false, ct);
        await scenario.Intents.Enqueue(tour.CatalogTourId, [photo], null, canPublish: true, ct);
        await scenario.Retire(tour, ct);

        // Act
        await scenario.Service.ApplyGalleryIntents(tour.CatalogTourId, 1, ct);
        var stream = await scenario.Stream(tour, ct);

        // Assert
        stream.Count.ShouldBe(2);
        stream[1].Data.ShouldBeOfType<CatalogTourRetired>();
        stream.Select(envelope => envelope.Data).OfType<CatalogTourGalleryChanged>().ShouldBeEmpty();
    }

    [Fact]
    public async Task An_upload_journaled_before_the_gallery_has_a_baseline_waits_for_the_bootstrap()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var uploaded = await scenario.AddPhoto(tour.CatalogTourId, 0, isCover: false, ct);
        scenario.Intents.EnqueueUpload(tour.CatalogTourId, uploaded, canPublish: true);

        // Act
        await scenario.Service.ApplyGalleryIntents(tour.CatalogTourId, 1, ct);
        var stream = await scenario.Stream(tour, ct);

        // Assert
        stream.Count.ShouldBe(1);
    }

    [Fact]
    public async Task An_upload_already_included_by_the_bootstrap_is_acknowledged_without_duplicating_the_photo()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var uploaded = await scenario.AddPhoto(tour.CatalogTourId, 0, isCover: true, ct);
        scenario.Intents.EnqueueUpload(tour.CatalogTourId, uploaded, canPublish: true);
        var bootstrapped = await scenario.Service.BootstrapLegacyGallery(tour.CatalogTourId, canPublish: true, ct);

        // Act
        await scenario.Service.ApplyGalleryIntents(tour.CatalogTourId, 1, ct);
        var stream = await scenario.Stream(tour, ct);

        // Assert
        bootstrapped.Status.ShouldBe(ResultStatus.Ok);
        stream.Count.ShouldBe(3);
        var acknowledged = stream[2].Data.ShouldBeOfType<CatalogTourGalleryChanged>();
        acknowledged.IntentSequence.ShouldBe(1);
        acknowledged.PhotoIds.ShouldBe([uploaded]);
        acknowledged.CoverId.ShouldBe(uploaded);
    }

    [Fact]
    public async Task An_upload_is_appended_after_the_authored_gallery_and_keeps_its_cover()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var authored = await scenario.AddPhoto(tour.CatalogTourId, 0, isCover: false, ct);
        var changed = await scenario.Service.ChangeGallery(tour.CatalogTourId, [authored], authored, 1, canPublish: true, ct);
        var uploaded = await scenario.AddPhoto(tour.CatalogTourId, 1, isCover: false, ct);
        scenario.Intents.EnqueueUpload(tour.CatalogTourId, uploaded, canPublish: true);

        // Act
        await scenario.Service.ApplyGalleryIntents(tour.CatalogTourId, 1, ct);
        var projected = await scenario.ReadModel.GetTour(tour.CatalogTourId, ct);

        // Assert
        changed.Status.ShouldBe(ResultStatus.Ok);
        var tourProjection = projected.ShouldNotBeNull();
        tourProjection.GalleryPhotoIds.ShouldNotBeNull().ShouldBe([authored, uploaded]);
        tourProjection.GalleryCoverId.ShouldBe(authored);
        tourProjection.StreamVersion.ShouldBe(3);
    }

    [Fact]
    public async Task A_placement_accepted_without_publish_permission_is_recorded_as_rejected_after_publication()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedPublished("andes-2026", ct);
        var photo = await scenario.AddPhoto(tour.CatalogTourId, 0, isCover: false, ct);
        await scenario.Intents.Enqueue(tour.CatalogTourId, [photo], null, canPublish: false, ct);
        var intent = await scenario.Intents.GetIntent(tour.CatalogTourId, 1, ct);

        // Act
        await scenario.Service.ApplyGalleryIntents(tour.CatalogTourId, 1, ct);
        var stream = await scenario.Stream(tour, ct);
        var projected = await scenario.ReadModel.GetTour(tour.CatalogTourId, ct);

        // Assert
        stream.Count.ShouldBe(4);
        var rejected = stream[3].Data.ShouldBeOfType<CatalogTourGalleryIntentRejected>();
        rejected.IntentId.ShouldBe(intent.ShouldNotBeNull().Id);
        rejected.IntentSequence.ShouldBe(1);
        var tourProjection = projected.ShouldNotBeNull();
        tourProjection.GalleryPhotoIds.ShouldBeNull();
        tourProjection.StreamVersion.ShouldBe(4);
    }

    [Fact]
    public async Task A_placement_without_publish_permission_waits_while_the_projection_still_shows_the_tour_as_public()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedPublished("andes-2026", ct);
        var photo = await scenario.AddPhoto(tour.CatalogTourId, 0, isCover: false, ct);
        await scenario.Intents.Enqueue(tour.CatalogTourId, [photo], null, canPublish: false, ct);
        scenario.ReadModel.FailNextPublicationProjection = true;
        Func<Task> unpublish = async () => _ = await scenario.Service.Unpublish(tour.CatalogTourId, 3, ct);
        Func<Task> drain = async () => await scenario.Service.ApplyGalleryIntents(tour.CatalogTourId, 1, ct);
        await unpublish.ShouldThrow<CatalogTourProjectionPendingException>();

        // Act
        var pending = await drain.ShouldThrow<CatalogTourProjectionPendingException>();
        var stream = await scenario.Stream(tour, ct);

        // Assert
        pending.InnerException.ShouldBeNull();
        stream.Count.ShouldBe(4);
        stream[3].Data.ShouldBeOfType<CatalogTourUnpublished>();
    }

    [Fact]
    public async Task A_queued_gallery_whose_photo_no_longer_belongs_to_the_tour_fails_without_being_applied()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        await scenario.Intents.Enqueue(tour.CatalogTourId, [Guid.CreateVersion7()], null, canPublish: true, ct);
        Func<Task> drain = async () => await scenario.Service.ApplyGalleryIntents(tour.CatalogTourId, 1, ct);

        // Act
        var failure = await drain.ShouldThrow<InvalidOperationException>();
        var stream = await scenario.Stream(tour, ct);

        // Assert
        failure.Message.ShouldBe("The queued placement no longer passes Catalog gallery validation.");
        stream.Count.ShouldBe(1);
    }
}
