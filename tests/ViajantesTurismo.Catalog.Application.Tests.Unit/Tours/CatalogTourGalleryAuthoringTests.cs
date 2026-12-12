using SharedKernel.Galleries;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Application.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

/// <summary>Verifies gallery authoring through the Catalog tour authoring service.</summary>
[Trait(TestTraitNames.AreaName, TestAreas.Catalog)]
public sealed class CatalogTourGalleryAuthoringTests
{
    [Fact]
    public async Task Queueing_a_gallery_with_a_photo_of_another_tour_is_invalid_and_accepts_nothing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var other = await scenario.SeedDraft("patagonia-2026", ct);
        var foreign = await scenario.AddPhoto(other.CatalogTourId, 0, isCover: false, ct);

        // Act
        var result = await scenario.Service.QueueGallery(tour.CatalogTourId, [foreign], null, 1, 0, canPublish: true, ct);
        var accepted = await scenario.Intents.GetHighWatermark(tour.CatalogTourId, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().ShouldContain(entry => entry.Key == AlbumFields.PhotoIds);
        accepted.ShouldBe(0);
    }

    [Fact]
    public async Task The_next_gallery_waits_while_the_projection_of_an_applied_one_failed()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var photo = await scenario.AddPhoto(tour.CatalogTourId, 0, isCover: false, ct);
        var queued = await scenario.Service.QueueGallery(tour.CatalogTourId, [photo], photo, 1, 0, canPublish: true, ct);
        scenario.ReadModel.FailNextGalleryProjection = true;
        Func<Task> apply = async () => await scenario.Service.ApplyGalleryIntents(tour.CatalogTourId, queued.Value, ct);

        // Act
        var committed = await apply.ShouldThrow<CatalogTourProjectionPendingException>();
        var next = await scenario.Service.QueueGallery(tour.CatalogTourId, [], null, 2, queued.Value, canPublish: true, ct);
        var stream = await scenario.Stream(tour, ct);
        var projected = await scenario.ReadModel.GetTour(tour.CatalogTourId, ct);

        // Assert
        committed.InnerException.ShouldBeOfType<InvalidOperationException>().Message.ShouldBe("Simulated gallery projection failure.");
        next.Status.ShouldBe(ResultStatus.Conflict);
        next.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("Accepted gallery placement is still pending.");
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
