using ImageMagick;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Domain.PublicContent;
using ViajantesTurismo.Catalog.Infrastructure.Media;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Media;

[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class MediaUploadPostgreSqlTests(HostedTestFixture shared)
{
    [Fact]
    public async Task Of_two_identical_uploads_at_the_same_time_one_is_stored_and_the_retry_of_the_other_reuses_it()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await GalleryPlacementPostgreSqlScenario.Create(shared, ct);
        await scenario.MigrateToLatest(ct);
        var objects = MediaObjectStoreTestFactory.Create();
        var scanner = new ConcurrentUploadScanner(2);
        var tourId = Guid.CreateVersion7();
        using var image = new MagickImage(MagickColors.Blue, 64, 32);
        var bytes = image.ToByteArray(MagickFormat.Jpeg);
        using var firstContent = new MemoryStream(bytes);
        using var secondContent = new MemoryStream(bytes);
        using var retryContent = new MemoryStream(bytes);
        var firstUpload = new MediaImageUploadIntakeRequest(
            Guid.CreateVersion7(), firstContent, "first.jpg", "image/jpeg", bytes.Length, "Blue boat", [new(tourId, 0, true)]);
        var secondUpload = firstUpload with
        {
            MediaImageId = Guid.CreateVersion7(),
            Content = secondContent,
            FileName = "second.jpeg",
            AltText = " Blue  boat ",
            TourLinks = [new(tourId, 1, false)]
        };

        await using var gate = await TableInsertLock.Take(scenario.ConnectionString, "\"PublicMediaImages\"", ct);

        // Act
        var pending = Task.WhenAll(
            scenario.AcceptUpload(firstUpload, scanner, objects, ct).AsTask(),
            scenario.AcceptUpload(secondUpload, scanner, objects, ct).AsTask());
        await gate.WaitForWaiters(2, ct);
        await gate.Commit(ct);
        var uploads = await pending;
        var stored = uploads.Where(static upload => upload.IsSuccess).ShouldHaveSingleItem().Value.Image;
        var refused = uploads.Where(static upload => upload.IsFailure).ShouldHaveSingleItem();
        var refusedUpload = stored.Id == firstUpload.MediaImageId ? secondUpload : firstUpload;
        var retry = refusedUpload with
        {
            Content = retryContent
        };
        var retried = await scenario.AcceptUpload(retry, new ConcurrentUploadScanner(1), objects, ct);
        var (images, events) = await scenario.ReadUploadCounts(ct);

        // Assert
        refused.Status.ShouldBe(ResultStatus.Conflict);
        refused.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(
            "The tour or its gallery changed during this upload, and nothing was saved. Retry the upload.");
        retried.IsSuccess.ShouldBeTrue();
        retried.Value.Image.Id.ShouldBe(stored.Id);
        retried.Value.OriginalStoredEvent.ShouldBeNull();
        images.ShouldBe(1);
        events.ShouldBe(1L);
        objects.ObjectKeys.ShouldHaveSingleItem().ShouldBe(stored.SourceObjectKey);
    }

    [Theory]
    [InlineData("blank-tag")]
    [InlineData("negative-order")]
    public async Task Matching_clean_bytes_do_not_reuse_an_image_when_editorial_metadata_is_invalid(string invalidField)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await GalleryPlacementPostgreSqlScenario.Create(shared, ct);
        await scenario.MigrateToLatest(ct);
        var objects = MediaObjectStoreTestFactory.Create();
        var scanner = new ConcurrentUploadScanner(1);
        var tourId = Guid.CreateVersion7();
        using var image = new MagickImage(MagickColors.Blue, 64, 32);
        var bytes = image.ToByteArray(MagickFormat.Jpeg);
        using var firstContent = new MemoryStream(bytes);
        using var secondContent = new MemoryStream(bytes);
        var first = new MediaImageUploadIntakeRequest(
            Guid.CreateVersion7(), firstContent, "first.jpg", "image/jpeg", bytes.Length, "Blue boat",
            [new(tourId, 0, true)], Tags: ["river"]);
        var second = first with
        {
            MediaImageId = Guid.CreateVersion7(),
            Content = secondContent,
            Tags = invalidField == "blank-tag" ? ["river", " "] : first.Tags,
            TourLinks = invalidField == "negative-order" ? [new(tourId, -1, false)] : first.TourLinks,
        };

        // Act
        var accepted = await scenario.AcceptUpload(first, scanner, objects, ct);
        var rejected = await scenario.AcceptUpload(second, scanner, objects, ct);
        var (images, events) = await scenario.ReadUploadCounts(ct);

        // Assert
        accepted.IsSuccess.ShouldBeTrue();
        rejected.Status.ShouldBe(ResultStatus.Invalid);
        images.ShouldBe(1);
        events.ShouldBe(1L);
        objects.ObjectKeys.ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData("alt")]
    [InlineData("caption")]
    [InlineData("tags")]
    [InlineData("gallery")]
    [InlineData("bytes")]
    public async Task Changing_content_editorial_attributes_or_gallery_creates_independent_images(string difference)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await GalleryPlacementPostgreSqlScenario.Create(shared, ct);
        await scenario.MigrateToLatest(ct);
        var objects = MediaObjectStoreTestFactory.Create();
        var scanner = new ConcurrentUploadScanner(1);
        var tourId = Guid.CreateVersion7();
        using var blue = new MagickImage(MagickColors.Blue, 64, 32);
        var original = blue.ToByteArray(MagickFormat.Jpeg);
        blue.Comment = "The upload sanitizer removes this JPEG comment.";
        var changed = difference == "bytes" ? blue.ToByteArray(MagickFormat.Jpeg) : original;
        using var firstContent = new MemoryStream(original);
        using var secondContent = new MemoryStream(changed);
        var firstUpload = new MediaImageUploadIntakeRequest(
            Guid.CreateVersion7(), firstContent, "first.jpg", "image/jpeg", original.Length, "Boat", [new(tourId, 0, true)]);
        var secondUpload = firstUpload with
        {
            MediaImageId = Guid.CreateVersion7(),
            Content = secondContent,
            Length = changed.Length,
            TourLinks = [new(tourId, 1, false)]
        };
        secondUpload = difference switch
        {
            "alt" => secondUpload with { AltText = "Sailing boat" },
            "caption" => secondUpload with { Caption = "On the lake" },
            "tags" => secondUpload with { Tags = ["sailing"] },
            "gallery" => secondUpload with { TourLinks = [new(Guid.CreateVersion7(), 0, true)] },
            _ => secondUpload
        };

        // Act
        var first = await scenario.AcceptUpload(firstUpload, scanner, objects, ct);
        var second = await scenario.AcceptUpload(secondUpload, scanner, objects, ct);
        var (images, events) = await scenario.ReadUploadCounts(ct);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        second.IsSuccess.ShouldBeTrue();
        second.Value.Image.Id.ShouldBe(secondUpload.MediaImageId);
        second.Value.Image.Id.ShouldNotBe(first.Value.Image.Id);
        images.ShouldBe(2);
        events.ShouldBe(2L);
        objects.Puts.Count.ShouldBe(2);
        objects.ObjectKeys.Count.ShouldBe(2);
        if (difference == "bytes")
        {
            second.Value.Image.Checksum.ShouldBe(first.Value.Image.Checksum);
        }
    }

    [Fact]
    public async Task Failed_gallery_save_removes_the_candidate_object_and_allows_retry()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await GalleryPlacementPostgreSqlScenario.Create(shared, ct);
        await scenario.MigrateToLatest(ct);
        var objects = MediaObjectStoreTestFactory.Create();
        var scanner = new ConcurrentUploadScanner(1);
        var tourId = Guid.CreateVersion7();
        using var image = new MagickImage(MagickColors.Blue, 64, 32);
        var bytes = image.ToByteArray(MagickFormat.Jpeg);
        using var occupiedContent = new MemoryStream(bytes);
        using var failedContent = new MemoryStream(bytes);
        using var retryContent = new MemoryStream(bytes);
        var occupied = new MediaImageUploadIntakeRequest(
            Guid.CreateVersion7(), occupiedContent, "boat.jpg", "image/jpeg", bytes.Length, "First caption", [new(tourId, 0, true)]);
        var candidate = occupied with
        {
            MediaImageId = Guid.CreateVersion7(),
            Content = failedContent,
            AltText = "Second caption"
        };
        var retry = candidate with
        {
            Content = retryContent,
            TourLinks = [new(tourId, 1, false)]
        };
        var accepted = await scenario.AcceptUpload(occupied, scanner, objects, ct);

        // Act
        var failed = await scenario.AcceptUpload(candidate, scanner, objects, ct);
        var retried = await scenario.AcceptUpload(retry, scanner, objects, ct);
        var (images, events) = await scenario.ReadUploadCounts(ct);

        // Assert
        accepted.IsSuccess.ShouldBeTrue();
        failed.Status.ShouldBe(ResultStatus.Conflict);
        retried.IsSuccess.ShouldBeTrue();
        retried.Value.Image.Id.ShouldBe(candidate.MediaImageId);
        images.ShouldBe(2);
        events.ShouldBe(2L);
        objects.Puts.Count.ShouldBe(3);
        objects.Deletes.Count.ShouldBe(1);
        objects.ObjectKeys.Count.ShouldBe(2);
        objects.ObjectKeys.ShouldContain(accepted.Value.Image.SourceObjectKey);
        objects.ObjectKeys.ShouldContain(retried.Value.Image.SourceObjectKey);
    }

    [Theory]
    [InlineData(MediaUploadScanStatus.Rejected, ResultStatus.Invalid)]
    [InlineData(MediaUploadScanStatus.Failed, ResultStatus.Unavailable)]
    public async Task Duplicate_upload_honors_the_current_scanner_verdict(MediaUploadScanStatus verdict, ResultStatus status)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await GalleryPlacementPostgreSqlScenario.Create(shared, ct);
        await scenario.MigrateToLatest(ct);
        var objects = MediaObjectStoreTestFactory.Create();
        var deniedScanner = new ConcurrentUploadScanner(1, verdict);
        using var image = new MagickImage(MagickColors.Blue, 64, 32);
        var bytes = image.ToByteArray(MagickFormat.Jpeg);
        using var firstContent = new MemoryStream(bytes);
        using var retryContent = new MemoryStream(bytes);
        var upload = new MediaImageUploadIntakeRequest(
            Guid.CreateVersion7(), firstContent, "boat.jpg", "image/jpeg", bytes.Length, "Boat", [new(Guid.CreateVersion7(), 0, true)]);
        var prior = await scenario.AcceptUpload(upload, new ConcurrentUploadScanner(1), objects, ct);

        // Act
        var retry = await scenario.AcceptUpload(
            upload with
            {
                MediaImageId = Guid.CreateVersion7(),
                Content = retryContent
            }, deniedScanner, objects, ct);
        var (images, events) = await scenario.ReadUploadCounts(ct);

        // Assert
        prior.IsSuccess.ShouldBeTrue();
        retry.Status.ShouldBe(status);
        deniedScanner.Scans.ShouldBe(1);
        images.ShouldBe(1);
        events.ShouldBe(1L);
        objects.Puts.Count.ShouldBe(1);
        objects.ObjectKeys.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Replaying_after_processing_reuses_the_image_until_its_editorial_content_changes()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await GalleryPlacementPostgreSqlScenario.Create(shared, ct);
        await scenario.MigrateToLatest(ct);
        var objects = MediaObjectStoreTestFactory.Create();
        var scanner = new ConcurrentUploadScanner(1);
        var tourId = Guid.CreateVersion7();
        using var image = new MagickImage(MagickColors.Blue, 64, 32);
        var bytes = image.ToByteArray(MagickFormat.Jpeg);
        using var originalContent = new MemoryStream(bytes);
        using var replayContent = new MemoryStream(bytes);
        using var nextContent = new MemoryStream(bytes);
        var initial = new MediaImageUploadIntakeRequest(
            Guid.CreateVersion7(), originalContent, "boat.jpg", "image/jpeg", bytes.Length, "Boat", [new(tourId, 0, true)]);
        var accepted = await scenario.AcceptUpload(initial, scanner, objects, ct);
        accepted.IsSuccess.ShouldBeTrue();
        await using var processingContext = scenario.CreateDbContext();
        var processingStore = new EfPublicMediaImageStore(processingContext);
        var uploaded = await processingStore.GetImage(initial.MediaImageId, ct);
        var processed = uploaded.ShouldNotBeNull().FailProcessing();
        processed.IsSuccess.ShouldBeTrue();
        await processingStore.Upsert(processed.Value, GalleryEditPermit.Unrestricted, ct);

        // Act
        var replay = await scenario.AcceptUpload(
            initial with
            {
                MediaImageId = Guid.CreateVersion7(),
                Content = replayContent,
                TourLinks = [new(tourId, 1, false)]
            },
            scanner, objects, ct);
        await using var editingContext = scenario.CreateDbContext();
        var imageStore = new EfPublicMediaImageStore(editingContext);
        var reused = await imageStore.GetImage(initial.MediaImageId, ct);
        var current = reused.ShouldNotBeNull();
        var edited = current.SetReviewedAccessibilityText(PublicContentCultures.Supported.Default, "Sailing boat", null, false);
        await imageStore.Upsert(current, GalleryEditPermit.Unrestricted, ct);
        var sameOriginalWithInitialText = await scenario.AcceptUpload(
            initial with
            {
                MediaImageId = Guid.CreateVersion7(),
                Content = nextContent,
                TourLinks = [new(tourId, 1, false)]
            },
            scanner, objects, ct);
        var storedEditedImage = await imageStore.GetImage(initial.MediaImageId, ct);
        var (images, events) = await scenario.ReadUploadCounts(ct);

        // Assert
        replay.IsSuccess.ShouldBeTrue();
        replay.Value.Image.Id.ShouldBe(initial.MediaImageId);
        replay.Value.Image.ProcessingStatus.ShouldBe(MediaImageProcessingStatus.Failed);
        edited.IsSuccess.ShouldBeTrue();
        sameOriginalWithInitialText.IsSuccess.ShouldBeTrue();
        sameOriginalWithInitialText.Value.Image.Id.ShouldNotBe(initial.MediaImageId);
        storedEditedImage.ShouldNotBeNull().AltText.ShouldBe("Sailing boat");
        images.ShouldBe(2);
        events.ShouldBe(2L);
        objects.ObjectKeys.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Duplicate_upload_honors_tighter_decode_limits()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await GalleryPlacementPostgreSqlScenario.Create(shared, ct);
        await scenario.MigrateToLatest(ct);
        var objects = MediaObjectStoreTestFactory.Create();
        var scanner = new ConcurrentUploadScanner(1);
        using var image = new MagickImage(MagickColors.Blue, 64, 32);
        var bytes = image.ToByteArray(MagickFormat.Jpeg);
        using var firstContent = new MemoryStream(bytes);
        using var retryContent = new MemoryStream(bytes);
        var upload = new MediaImageUploadIntakeRequest(
            Guid.CreateVersion7(), firstContent, "boat.jpg", "image/jpeg", bytes.Length, "Boat", [new(Guid.CreateVersion7(), 0, true)]);
        var prior = await scenario.AcceptUpload(upload, scanner, objects, ct);

        // Act
        var retry = await scenario.AcceptUpload(
            upload with
            {
                MediaImageId = Guid.CreateVersion7(),
                Content = retryContent
            }, scanner, objects, ct,
            new MediaUploadValidationOptions { MaxDecodedPixelCount = 1024 });
        var (images, events) = await scenario.ReadUploadCounts(ct);

        // Assert
        prior.IsSuccess.ShouldBeTrue();
        retry.Status.ShouldBe(ResultStatus.Invalid);
        images.ShouldBe(1);
        events.ShouldBe(1L);
        objects.ObjectKeys.Count.ShouldBe(1);
    }
}
