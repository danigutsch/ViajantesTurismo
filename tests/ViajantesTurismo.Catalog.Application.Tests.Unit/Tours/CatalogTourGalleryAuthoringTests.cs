using SharedKernel.Galleries;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Domain.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

/// <summary>Verifies direct, queued and bootstrapped gallery authoring through the Catalog tour authoring service.</summary>
[Trait(TestTraitNames.AreaName, TestAreas.Catalog)]
public sealed class CatalogTourGalleryAuthoringTests
{
    [Fact]
    public async Task Changing_the_gallery_of_an_unknown_tour_is_not_found()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();

        // Act
        var result = await scenario.Service.ChangeGallery(Guid.CreateVersion7(), [], null, 1, canPublish: true, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("The Catalog tour was not found.");
    }

    [Fact]
    public async Task Changing_the_gallery_stores_the_authored_order_and_cover_and_projects_them()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var first = await scenario.AddPhoto(tour.CatalogTourId, 0, isCover: false, ct);
        var cover = await scenario.AddPhoto(tour.CatalogTourId, 1, isCover: false, ct);

        // Act
        var result = await scenario.Service.ChangeGallery(tour.CatalogTourId, [cover, first], cover, 1, canPublish: false, ct);
        var stream = await scenario.Stream(tour, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Ok);
        result.Value.GalleryPhotoIds.ShouldNotBeNull().ShouldBe([cover, first]);
        result.Value.GalleryCoverId.ShouldBe(cover);
        result.Value.StreamVersion.ShouldBe(2);
        stream.Count.ShouldBe(2);
        var stored = stream[1].Data.ShouldBeOfType<CatalogTourGalleryChanged>();
        stored.PhotoIds.ShouldBe([cover, first]);
        stored.CoverId.ShouldBe(cover);
        stored.IntentSequence.ShouldBeNull();
        stream[1].CausationEventId.ShouldBeNull();
    }

    [Fact]
    public async Task A_caller_without_publish_permission_cannot_change_the_gallery_of_a_published_tour()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedPublished("andes-2026", ct);
        var photo = await scenario.AddPhoto(tour.CatalogTourId, 0, isCover: false, ct);

        // Act
        var result = await scenario.Service.ChangeGallery(tour.CatalogTourId, [photo], null, 3, canPublish: false, ct);
        var stream = await scenario.Stream(tour, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Forbidden);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("The current tour does not permit gallery changes by this caller.");
        stream.Count.ShouldBe(3);
    }

    [Fact]
    public async Task A_direct_gallery_change_waits_while_an_accepted_placement_is_still_pending()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var photo = await scenario.AddPhoto(tour.CatalogTourId, 0, isCover: false, ct);
        var queued = await scenario.Service.QueueGallery(tour.CatalogTourId, [photo], null, 1, 0, canPublish: true, ct);

        // Act
        var result = await scenario.Service.ChangeGallery(tour.CatalogTourId, [], null, 1, canPublish: true, ct);
        var stream = await scenario.Stream(tour, ct);

        // Assert
        queued.Status.ShouldBe(ResultStatus.Ok);
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("Accepted gallery placement is still pending.");
        stream.Count.ShouldBe(1);
    }

    [Fact]
    public async Task A_gallery_that_names_a_photo_outside_the_tour_is_invalid_and_stores_nothing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var other = await scenario.SeedDraft("patagonia-2026", ct);
        var foreign = await scenario.AddPhoto(other.CatalogTourId, 0, isCover: false, ct);

        // Act
        var result = await scenario.Service.ChangeGallery(tour.CatalogTourId, [foreign], null, 1, canPublish: true, ct);
        var stream = await scenario.Stream(tour, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().ShouldContain(entry => entry.Key == AlbumFields.PhotoIds);
        stream.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Repeating_the_projected_gallery_returns_it_without_storing_another_change()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var photo = await scenario.AddPhoto(tour.CatalogTourId, 0, isCover: false, ct);
        var first = await scenario.Service.ChangeGallery(tour.CatalogTourId, [photo], photo, 1, canPublish: true, ct);

        // Act
        var repeated = await scenario.Service.ChangeGallery(tour.CatalogTourId, [photo], photo, 2, canPublish: true, ct);
        var stream = await scenario.Stream(tour, ct);

        // Assert
        first.Status.ShouldBe(ResultStatus.Ok);
        repeated.Status.ShouldBe(ResultStatus.Ok);
        repeated.Value.ShouldBe(first.Value);
        stream.Count.ShouldBe(2);
    }

    [Fact]
    public async Task A_gallery_change_whose_projection_failed_stays_pending_when_it_is_repeated()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var photo = await scenario.AddPhoto(tour.CatalogTourId, 0, isCover: false, ct);
        scenario.ReadModel.FailNextGalleryProjection = true;
        Func<Task> change = async () => _ = await scenario.Service.ChangeGallery(tour.CatalogTourId, [photo], photo, 1, canPublish: true, ct);
        Func<Task> repeat = async () => _ = await scenario.Service.ChangeGallery(tour.CatalogTourId, [photo], photo, 2, canPublish: true, ct);

        // Act
        var committed = await change.ShouldThrow<CatalogTourProjectionPendingException>();
        var repeated = await repeat.ShouldThrow<CatalogTourProjectionPendingException>();
        var stream = await scenario.Stream(tour, ct);
        var projected = await scenario.ReadModel.GetTour(tour.CatalogTourId, ct);

        // Assert
        committed.InnerException.ShouldBeOfType<InvalidOperationException>().Message.ShouldBe("Simulated gallery projection failure.");
        repeated.InnerException.ShouldBeNull();
        stream.Count.ShouldBe(2);
        projected.ShouldNotBeNull().GalleryPhotoIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task Queueing_refuses_a_negative_observed_placement_sequence()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        Func<Task> queue = async () => _ = await scenario.Service.QueueGallery(tour.CatalogTourId, [], null, 1, -1, canPublish: true, ct);

        // Act
        var refused = await queue.ShouldThrow<ArgumentOutOfRangeException>();
        var accepted = await scenario.Intents.GetHighWatermark(tour.CatalogTourId, ct);

        // Assert
        refused.ParamName.ShouldBe("expectedPlacementSequence");
        accepted.ShouldBe(0);
    }

    [Fact]
    public async Task Queueing_a_gallery_for_an_unknown_tour_is_not_found()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var unknown = Guid.CreateVersion7();

        // Act
        var result = await scenario.Service.QueueGallery(unknown, [], null, 1, 0, canPublish: true, ct);
        var accepted = await scenario.Intents.GetHighWatermark(unknown, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("The Catalog tour was not found.");
        accepted.ShouldBe(0);
    }

    [Fact]
    public async Task Queueing_accepts_a_valid_gallery_as_the_next_placement_without_changing_the_tour()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var first = await scenario.AddPhoto(tour.CatalogTourId, 0, isCover: false, ct);
        var second = await scenario.AddPhoto(tour.CatalogTourId, 1, isCover: false, ct);

        // Act
        var result = await scenario.Service.QueueGallery(tour.CatalogTourId, [second, first], second, 1, 0, canPublish: false, ct);
        var intent = await scenario.Intents.GetIntent(tour.CatalogTourId, 1, ct);
        var stream = await scenario.Stream(tour, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Ok);
        result.Value.ShouldBe(1);
        var accepted = intent.ShouldNotBeNull();
        accepted.PhotoIds.ShouldBe([second, first]);
        accepted.CoverId.ShouldBe(second);
        accepted.CanPublish.ShouldBeFalse();
        accepted.AppendsUploadedPhoto.ShouldBeFalse();
        stream.Count.ShouldBe(1);
    }

    [Fact]
    public async Task A_caller_without_publish_permission_cannot_queue_a_gallery_for_a_published_tour()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedPublished("andes-2026", ct);

        // Act
        var result = await scenario.Service.QueueGallery(tour.CatalogTourId, [], null, 3, 0, canPublish: false, ct);
        var accepted = await scenario.Intents.GetHighWatermark(tour.CatalogTourId, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Forbidden);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("The current tour does not permit gallery changes by this caller.");
        accepted.ShouldBe(0);
    }

    [Theory]
    [InlineData(0, "Gallery placement changed. Read the current gallery before editing.")]
    [InlineData(1, "Accepted gallery placement is still pending.")]
    public async Task Queueing_is_a_conflict_until_the_editor_has_seen_the_latest_placement_applied(long observedSequence, string detail)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var photo = await scenario.AddPhoto(tour.CatalogTourId, 0, isCover: false, ct);
        var earlier = await scenario.Service.QueueGallery(tour.CatalogTourId, [photo], null, 1, 0, canPublish: true, ct);

        // Act
        var result = await scenario.Service.QueueGallery(tour.CatalogTourId, [], null, 1, observedSequence, canPublish: true, ct);
        var accepted = await scenario.Intents.GetHighWatermark(tour.CatalogTourId, ct);

        // Assert
        earlier.Status.ShouldBe(ResultStatus.Ok);
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(detail);
        accepted.ShouldBe(1);
    }

    [Fact]
    public async Task Queueing_a_gallery_with_a_cover_outside_its_photos_is_invalid_and_accepts_nothing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var photo = await scenario.AddPhoto(tour.CatalogTourId, 0, isCover: false, ct);
        var outside = await scenario.AddPhoto(tour.CatalogTourId, 1, isCover: false, ct);

        // Act
        var result = await scenario.Service.QueueGallery(tour.CatalogTourId, [photo], outside, 1, 0, canPublish: true, ct);
        var accepted = await scenario.Intents.GetHighWatermark(tour.CatalogTourId, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().ShouldContain(entry => entry.Key == AlbumFields.CoverId);
        accepted.ShouldBe(0);
    }
}
