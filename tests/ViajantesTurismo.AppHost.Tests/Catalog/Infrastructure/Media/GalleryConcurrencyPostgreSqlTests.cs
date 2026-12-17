using ImageMagick;
using SharedKernel.Npgsql.Testing;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Contracts.IntegrationEvents.Media;
using ViajantesTurismo.Catalog.Domain.PublicContent;
using ViajantesTurismo.Catalog.Testing.Infrastructure;
using ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Tours;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Media;

/// <summary>Verifies that of two gallery changes that meet, the late one fails and saves nothing.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[TestScope(TestScope.Integration)]
public sealed class GalleryConcurrencyPostgreSqlTests(HostedTestFixture shared)
{
    private const string ReviewedText = "Riders at dawn";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_editor_who_cannot_publish_does_not_change_a_photo_after_its_tour_was_published(bool unpublishedAgain)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var editor = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        await using var publisher = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var tour = await editor.SeedPublishableDraft(ct);
        var seeded = PublicMediaImageTestFactory.CreateReadyImage(tour.Id, "one.jpg", "one-640.jpg", "sha256:one", "One");
        await editor.Images.Upsert(seeded, GalleryEditPermit.Unrestricted, ct);
        var read = await editor.Images.GetImage(seeded.Id, ct);
        var photo = read.ShouldNotBeNull();
        var permission = await editor.MutationGuard.Check([tour.Id], canPublish: false, ct);
        var review = photo.SetReviewedAccessibilityText(PublicContentCultures.Supported.Default, ReviewedText, null, isDecorative: false);

        // Act
        await publisher.Writer.Publish(tour.Id, 2, ct);
        if (unpublishedAgain)
        {
            await publisher.Writer.Unpublish(tour.Id, 3, ct);
        }

        Func<Task> save = async () => await editor.Images.Upsert(photo, permission.Value, ct);

        // Assert
        review.IsSuccess.ShouldBeTrue();
        permission.IsSuccess.ShouldBeTrue();
        _ = await save.ShouldThrow<MediaGalleryPlacementConflictException>();
        var stored = await publisher.Images.GetImage(seeded.Id, ct);
        stored.ShouldNotBeNull().AltText.ShouldBe("One");
        var checkedAgain = await publisher.MutationGuard.Check([tour.Id], canPublish: false, ct);
        checkedAgain.IsSuccess.ShouldBe(unpublishedAgain);
    }

    [Fact]
    public async Task An_editor_who_cannot_publish_changes_photos_again_after_the_tour_was_unpublished()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var tour = await scenario.SeedPublishableDraft(ct);
        await scenario.Writer.Publish(tour.Id, 2, ct);
        await scenario.Writer.Unpublish(tour.Id, 3, ct);
        var photo = PublicMediaImageTestFactory.CreateReadyImage(tour.Id, "one.jpg", "one-640.jpg", "sha256:one", "One");

        // Act
        var permission = await scenario.MutationGuard.Check([tour.Id], canPublish: false, ct);
        await scenario.Images.Upsert(photo, permission.Value, ct);

        // Assert
        permission.Value.Tours.ShouldBe([new ObservedTourPublication(tour.AdminTourId, 4)]);
        var stored = await scenario.Images.GetImage(photo.Id, ct);
        stored.ShouldNotBeNull().AltText.ShouldBe("One");
    }

    [Fact]
    public async Task Photo_edits_of_a_draft_do_not_stop_each_other_or_the_publication()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var tour = await scenario.SeedPublishableDraft(ct);
        var first = PublicMediaImageTestFactory.CreateReadyImage(tour.Id, "one.jpg", "one-640.jpg", "sha256:one", "One");
        var second = PublicMediaImageTestFactory.CreateReadyImage(tour.Id, "two.jpg", "two-640.jpg", "sha256:two", "Two");
        var permission = await scenario.MutationGuard.Check([tour.Id], canPublish: false, ct);

        // Act
        await scenario.Images.Upsert(first, permission.Value, ct);
        await scenario.Images.Upsert(second, permission.Value, ct);
        await scenario.Writer.Publish(tour.Id, 2, ct);

        // Assert
        var images = await scenario.Images.ListByTour(tour.Id, ct);
        images.Select(image => image.Id).ShouldBe(new[] { first.Id, second.Id }.Order());
        var published = await scenario.ReadTour(tour.Id, ct);
        published.IsPubliclyVisible.ShouldBeTrue();
    }

    [Fact]
    public async Task An_upload_of_an_editor_who_cannot_publish_fails_when_the_tour_is_published_before_it_is_saved()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var tour = await scenario.SeedPublishableDraft(ct);
        using var image = new MagickImage(MagickColors.Blue, 320, 160);
        var bytes = image.ToByteArray(MagickFormat.Jpeg);
        using var content = new MemoryStream(bytes);
        var request = new MediaImageUploadIntakeRequest(
            Guid.CreateVersion7(), content, "boat.jpg", "image/jpeg", bytes.Length, "Blue boat", []);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var scanner = new ExactGalleryUploadScanner(bytes, release.Task);
        var objects = MediaObjectStoreTestFactory.Create();
        var outboxBefore = await scenario.CountOutbox(ct);

        // Act
        var pending = scenario.AcceptUpload(tour.Id, request, scanner, objects, ct).AsTask();
        await scanner.Started.WaitAsync(ct);
        await scenario.Writer.Publish(tour.Id, 2, ct);
        release.SetResult();
        var upload = await pending;

        // Assert
        upload.Status.ShouldBe(ResultStatus.Conflict);
        var images = await scenario.Images.ListByTour(tour.Id, ct);
        images.ShouldBeEmpty();
        var sequence = await scenario.Intents.GetHighWatermark(tour.Id, ct);
        sequence.ShouldBe(0L);
        var outboxAfter = await scenario.CountOutbox(ct);
        outboxAfter.ShouldBe(outboxBefore);
        objects.ObjectKeys.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_upload_that_ends_after_another_upload_to_the_same_gallery_is_placed_after_it()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var tour = await scenario.SeedDraft(ct);
        using var image = new MagickImage(MagickColors.Blue, 320, 160);
        var bytes = image.ToByteArray(MagickFormat.Jpeg);
        using var slowContent = new MemoryStream(bytes);
        using var fastContent = new MemoryStream(bytes);
        var slow = new MediaImageUploadIntakeRequest(
            Guid.CreateVersion7(), slowContent, "slow.jpg", "image/jpeg", bytes.Length, "Slow boat", []);
        var fast = slow with
        {
            MediaImageId = Guid.CreateVersion7(),
            Content = fastContent,
            AltText = "Fast boat"
        };
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var slowScanner = new ExactGalleryUploadScanner(bytes, release.Task);
        var objects = MediaObjectStoreTestFactory.Create();

        // Act
        var pending = scenario.AcceptUpload(tour.Id, slow, slowScanner, objects, ct).AsTask();
        await slowScanner.Started.WaitAsync(ct);
        var first = await scenario.AcceptUpload(tour.Id, fast, new ExactGalleryUploadScanner(bytes), objects, ct);
        release.SetResult();
        var second = await pending;

        // Assert
        first.IsSuccess.ShouldBeTrue();
        second.IsSuccess.ShouldBeTrue();
        var firstPlacement = await scenario.Intents.GetIntent(tour.Id, 1, ct);
        firstPlacement.ShouldNotBeNull().PhotoIds.ShouldBe([fast.MediaImageId]);
        var secondPlacement = await scenario.Intents.GetIntent(tour.Id, 2, ct);
        secondPlacement.ShouldNotBeNull().PhotoIds.ShouldBe([slow.MediaImageId]);
        objects.ObjectKeys.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Of_two_uploads_that_take_the_same_place_one_fails_without_a_trace_and_its_retry_comes_next()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var tour = await scenario.SeedDraft(ct);
        using var image = new MagickImage(MagickColors.Blue, 320, 160);
        var bytes = image.ToByteArray(MagickFormat.Jpeg);
        using var oneContent = new MemoryStream(bytes);
        using var otherContent = new MemoryStream(bytes);
        using var retryContent = new MemoryStream(bytes);
        var one = new MediaImageUploadIntakeRequest(
            Guid.CreateVersion7(), oneContent, "boat.jpg", "image/jpeg", bytes.Length, "Blue boat", []);
        var other = one with
        {
            MediaImageId = Guid.CreateVersion7(),
            Content = otherContent,
            AltText = "Blue boat at noon"
        };
        var scanner = new ExactGalleryUploadScanner(bytes);
        var objects = MediaObjectStoreTestFactory.Create();
        await using var gate = await TableInsertLock.Take(database.DataSource, ["CatalogGalleryPlacementIntents"], ct);

        // Act
        var pending = Task.WhenAll(
            scenario.AcceptUpload(tour.Id, one, scanner, objects, ct).AsTask(),
            scenario.AcceptUpload(tour.Id, other, scanner, objects, ct).AsTask());
        await gate.WaitForWaiters(2, ct);
        await gate.Commit(ct);
        var uploads = await pending;
        var stored = uploads.Where(static upload => upload.IsSuccess).ShouldHaveSingleItem().Value.Image;
        var refused = uploads.Where(static upload => upload.IsFailure).ShouldHaveSingleItem();
        var refusedUpload = stored.Id == one.MediaImageId ? other : one;
        var deletedWithRefusal = objects.Deletes.Count;
        var retry = refusedUpload with
        {
            Content = retryContent
        };
        var retried = await scenario.AcceptUpload(tour.Id, retry, scanner, objects, ct);

        // Assert
        refused.Status.ShouldBe(ResultStatus.Conflict);
        deletedWithRefusal.ShouldBe(1);
        retried.IsSuccess.ShouldBeTrue();
        var firstPlacement = await scenario.Intents.GetIntent(tour.Id, 1, ct);
        firstPlacement.ShouldNotBeNull().PhotoIds.ShouldBe([stored.Id]);
        var secondPlacement = await scenario.Intents.GetIntent(tour.Id, 2, ct);
        secondPlacement.ShouldNotBeNull().PhotoIds.ShouldBe([refusedUpload.MediaImageId]);
        objects.ObjectKeys.Order().ShouldBe(new[] { stored.SourceObjectKey, retried.Value.Image.SourceObjectKey }.Order());
        var wakes = await scenario.CountOutbox(ct);
        wakes.ShouldBe(4L);
    }

    [Fact]
    public async Task Of_two_placements_queued_from_the_same_gallery_at_the_same_time_the_second_is_a_conflict()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var first = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        await using var second = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var tour = await first.SeedDraft(ct);
        var photo = PublicMediaImageTestFactory.CreateReadyImage(tour.Id, "one.jpg", "one-640.jpg", "sha256:one", "One");
        await first.Images.Upsert(photo, GalleryEditPermit.Unrestricted, ct);
        await using var gate = await TableInsertLock.Take(database.DataSource, ["CatalogGalleryPlacementIntents"], ct);

        // Act
        var pending = Task.WhenAll(
            first.Writer.QueueGallery(tour.Id, [photo.Id], photo.Id, 1, 0, canPublish: false, ct).AsTask(),
            second.Writer.QueueGallery(tour.Id, [], null, 1, 0, canPublish: false, ct).AsTask());
        await gate.WaitForWaiters(2, ct);
        await gate.Commit(ct);
        var results = await pending;

        // Assert
        results.Where(static result => result.IsSuccess).ShouldHaveSingleItem().Value.ShouldBe(1L);
        var refused = results.Where(static result => result.IsFailure).ShouldHaveSingleItem();
        refused.Status.ShouldBe(ResultStatus.Conflict);
        refused.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("Gallery placement changed. Read the current gallery before editing.");
        var sequence = await first.Intents.GetHighWatermark(tour.Id, ct);
        sequence.ShouldBe(1L);
        var wakes = await first.CountOutbox(ct);
        wakes.ShouldBe(1L);
    }

    [Fact]
    public async Task Image_processing_does_not_replace_a_review_that_was_saved_while_it_ran()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var worker = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        await using var editor = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        using var picture = new MagickImage(MagickColors.Blue, 320, 160);
        var tour = await editor.SeedDraft(ct);
        var photo = PublicMediaImageTestFactory.CreateReadyImage(tour.Id, "one.jpg", "one-640.jpg", "sha256:one", "One");
        await editor.Images.Upsert(photo, GalleryEditPermit.Unrestricted, ct);
        var objects = MediaObjectStoreTestFactory.Create();
        objects.Seed(photo.SourceObjectKey, picture.ToByteArray(MagickFormat.Jpeg), "image/jpeg");
        var racing = new ReviewOnImageReadStore(worker.Images, editor.Images, ReviewedText);
        var stored = new MediaImageOriginalStoredIntegrationEvent(
            Guid.CreateVersion7(), TimeProvider.System.GetUtcNow(), photo.Id, photo.SourceObjectKey, 1);

        // Act
        Func<Task> process = async () => await new MediaImageOriginalStoredIntegrationHandler(objects, racing).Handle(stored, ct);
        _ = await process.ShouldThrow<MediaImageChangedException>();
        var afterRace = await editor.Images.GetImage(photo.Id, ct);
        await new MediaImageOriginalStoredIntegrationHandler(objects, editor.Images).Handle(stored, ct);
        var afterNextDelivery = await editor.Images.GetImage(photo.Id, ct);

        // Assert
        afterRace.ShouldNotBeNull().AltText.ShouldBe(ReviewedText);
        afterRace.ResponsiveVariants.ShouldHaveSingleItem().ObjectKey.ShouldBe("one-640.jpg");
        afterNextDelivery.ShouldNotBeNull().AltText.ShouldBe(ReviewedText);
        afterNextDelivery.ResponsiveVariants.ShouldAllSatisfy(
            variant => variant.ObjectKey.ShouldStartWith($"media/{photo.Id:N}/v1/", StringComparison.Ordinal));
    }
}
