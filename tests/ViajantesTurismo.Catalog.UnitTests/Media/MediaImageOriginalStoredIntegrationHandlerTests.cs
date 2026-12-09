using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Contracts.IntegrationEvents.Media;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Domain.PublicContent;
using ViajantesTurismo.Catalog.Testing.Infrastructure;
using SharedKernel.Testing;

namespace ViajantesTurismo.Catalog.UnitTests.Media;

public sealed class MediaImageOriginalStoredIntegrationHandlerTests
{
    [Fact]
    [Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
    public async Task Processing_reloads_reviewed_metadata_after_waiting_for_a_gallery_edit()
    {
        // Arrange
        var imageId = Guid.CreateVersion7();
        var content = CatalogTestImages.CreateJpeg(320, 160);
        var original = PublicMediaImageTestFactory.CreatePendingImage(imageId, content.Length);
        var objects = MediaObjectStoreTestFactory.Create();
        objects.Seed("media/original.png", content, "image/jpeg");
        var images = new InMemoryPublicMediaImageStore(original);
        var mutationLock = new TestCatalogTourMutationLock();
        var observed = new ObservedCatalogTourMutationLock(mutationLock);
        await using var held = await mutationLock.Acquire([.. original.TourLinks.Select(link => link.CatalogTourId)], TestContext.Current.CancellationToken);
        var handler = new MediaImageOriginalStoredIntegrationHandler(objects, images, observed);
        var notification = new MediaImageOriginalStoredIntegrationEvent(Guid.CreateVersion7(), TimeProvider.System.GetUtcNow(), imageId, "media/original.png", 1);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));

        // Act
        var processing = handler.Handle(notification, timeout.Token).AsTask();
        await observed.AcquisitionStarted.WaitAsync(timeout.Token);
        var replacementResult = PublicMediaImage.Create(
            new PublicMediaImageMetadata
            {
                Id = imageId,
                SourceObjectKey = original.SourceObjectKey,
                Checksum = original.Checksum,
                ContentType = original.ContentType,
                FileSizeBytes = original.FileSizeBytes,
                Dimensions = original.Dimensions,
                ProcessingStatus = original.ProcessingStatus,
                AltText = "Reviewed replacement"
            }, original.ResponsiveVariants, original.Tags, original.TourLinks);
        replacementResult.IsSuccess.ShouldBeTrue();
        var replacement = replacementResult.Value;
        replacement.SetReviewedAccessibilityText(PublicContentCultures.EnglishUnitedStates, "Reviewed replacement", "Reviewed caption", false).IsSuccess.ShouldBeTrue();
        await images.Upsert(replacement, timeout.Token);

        // Assert
        processing.IsCompleted.ShouldBeFalse();

        // Act
        await held.DisposeAsync();
        await processing;

        // Assert
        images.Current.ProcessingStatus.ShouldBe(MediaImageProcessingStatus.Ready);
        images.Current.AltText.ShouldBe("Reviewed replacement");
        images.Current.Caption.ShouldBe("Reviewed caption");
        images.Current.RequiresHumanReview.ShouldBeFalse();
    }

    [Fact]
    public async Task Handle_processes_original_into_deterministic_public_variants()
    {
        // Arrange
        var mediaImageId = Guid.CreateVersion7();
        var content = CatalogTestImages.CreateJpeg(640, 320);
        var objectStore = MediaObjectStoreTestFactory.Create();
        objectStore.Seed("uploads/original.jpg", content, "image/jpeg");
        var imageStore = new InMemoryPublicMediaImageStore(PublicMediaImageTestFactory.CreatePendingImage(mediaImageId, content.Length));
        var handler = new MediaImageOriginalStoredIntegrationHandler(objectStore, imageStore, new TestCatalogTourMutationLock());
        var notification = new MediaImageOriginalStoredIntegrationEvent(
            Guid.CreateVersion7(),
            TimeProvider.System.GetUtcNow(),
            mediaImageId,
            "uploads/original.jpg",
            1);

        // Act
        await handler.Handle(notification, TestContext.Current.CancellationToken);
        await handler.Handle(notification, TestContext.Current.CancellationToken);

        // Assert
        imageStore.Current.ProcessingStatus.ShouldBe(MediaImageProcessingStatus.Ready);
        imageStore.Current.ResponsiveVariants.Count.ShouldBe(6);
        objectStore.ObjectKeys.Count.ShouldBe(9);
        objectStore.ObjectKeys.ShouldContain($"media/{mediaImageId:N}/v1/320-avif.avif");
        objectStore.ObjectKeys.ShouldContain($"media/{mediaImageId:N}/v1/640-jpeg.jpg");
        objectStore.ObjectKeys.ShouldNotContain($"media/{mediaImageId:N}/v1/960-jpeg.jpg");
        objectStore.ObjectKeys.ShouldContain($"media/{mediaImageId:N}/v1/thumb-webp.webp");
        objectStore.ObjectKeys.ShouldContain($"media/{mediaImageId:N}/v1/icon-ico.ico");
    }

    [Fact]
    public async Task Handle_stores_each_variant_from_a_read_only_stream_with_matching_bytes_and_length()
    {
        // Arrange
        var mediaImageId = Guid.CreateVersion7();
        var content = CatalogTestImages.CreateJpeg(640, 320);
        var objectStore = MediaObjectStoreTestFactory.Create();
        objectStore.Seed("uploads/original.jpg", content, "image/jpeg");
        var imageStore = new InMemoryPublicMediaImageStore(PublicMediaImageTestFactory.CreatePendingImage(mediaImageId, content.Length));
        var handler = new MediaImageOriginalStoredIntegrationHandler(objectStore, imageStore, new TestCatalogTourMutationLock());
        var notification = new MediaImageOriginalStoredIntegrationEvent(
            Guid.CreateVersion7(),
            TimeProvider.System.GetUtcNow(),
            mediaImageId,
            "uploads/original.jpg",
            1);

        // Act
        await handler.Handle(notification, TestContext.Current.CancellationToken);

        // Assert
        objectStore.Puts.Count.ShouldBe(8);
        foreach (var put in objectStore.Puts)
        {
            put.ContentStreamType.ShouldBe(typeof(ReadOnlyMemoryStream));
            put.ContentCanWrite.ShouldBeFalse();
            put.StartPosition.ShouldBe(0);
            put.BytesRead.ShouldBe(put.DeclaredLength);
            var putBytes = put.Content.ToArray();
            using var stored = await objectStore.OpenRead(put.ObjectKey, TestContext.Current.CancellationToken);
            using var storedBytes = new MemoryStream();
            await stored.Content.CopyToAsync(storedBytes, TestContext.Current.CancellationToken);
            storedBytes.ToArray().ShouldBe(putBytes);
        }

        foreach (var variant in imageStore.Current.ResponsiveVariants)
        {
            var put = objectStore.Puts.Where(candidate => candidate.ObjectKey == variant.ObjectKey).ShouldHaveSingleItem();
            variant.FileSizeBytes.ShouldBe(put.DeclaredLength);
        }
    }

    [Fact]
    public async Task Handle_reprocesses_ready_image_when_processing_version_changes()
    {
        // Arrange
        var mediaImageId = Guid.CreateVersion7();
        var content = CatalogTestImages.CreateJpeg(640, 320);
        var objectStore = MediaObjectStoreTestFactory.Create();
        objectStore.Seed("uploads/original.jpg", content, "image/jpeg");
        var imageStore = new InMemoryPublicMediaImageStore(PublicMediaImageTestFactory.CreatePendingImage(mediaImageId, content.Length));
        var handler = new MediaImageOriginalStoredIntegrationHandler(objectStore, imageStore, new TestCatalogTourMutationLock());

        // Act
        await handler.Handle(
            new MediaImageOriginalStoredIntegrationEvent(
                Guid.CreateVersion7(),
                TimeProvider.System.GetUtcNow(),
                mediaImageId,
                "uploads/original.jpg",
                1),
            TestContext.Current.CancellationToken);
        await handler.Handle(
            new MediaImageOriginalStoredIntegrationEvent(
                Guid.CreateVersion7(),
                TimeProvider.System.GetUtcNow(),
                mediaImageId,
                "uploads/original.jpg",
                2),
            TestContext.Current.CancellationToken);

        // Assert
        objectStore.ObjectKeys.ShouldContain($"media/{mediaImageId:N}/v1/640-jpeg.jpg");
        objectStore.ObjectKeys.ShouldContain($"media/{mediaImageId:N}/v2/640-jpeg.jpg");
        imageStore.Current.ResponsiveVariants.ShouldAllSatisfy(
            variant => variant.ObjectKey.Contains("/v2/", StringComparison.Ordinal).ShouldBe(true));
    }

    [Fact]
    public async Task Handle_keeps_ready_variants_when_reprocessing_fails()
    {
        // Arrange
        var mediaImageId = Guid.CreateVersion7();
        var objectStore = MediaObjectStoreTestFactory.Create();
        objectStore.Seed("uploads/not-image.bin", [0x01, 0x02, 0x03], "application/octet-stream");
        var existingImage = PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7(), mediaImageId, 0, true);
        var existingVariant = existingImage.ResponsiveVariants.ShouldHaveSingleItem();
        var imageStore = new InMemoryPublicMediaImageStore(existingImage);
        var handler = new MediaImageOriginalStoredIntegrationHandler(objectStore, imageStore, new TestCatalogTourMutationLock());

        // Act
        await handler.Handle(
            new MediaImageOriginalStoredIntegrationEvent(
                Guid.CreateVersion7(),
                TimeProvider.System.GetUtcNow(),
                mediaImageId,
                "uploads/not-image.bin",
                2),
            TestContext.Current.CancellationToken);

        // Assert
        imageStore.Current.ProcessingStatus.ShouldBe(MediaImageProcessingStatus.Ready);
        var currentVariant = imageStore.Current.ResponsiveVariants.ShouldHaveSingleItem();
        currentVariant.ObjectKey.ShouldBe(existingVariant.ObjectKey);
    }

    [Fact]
    public async Task Handle_marks_image_failed_when_the_original_cannot_be_decoded()
    {
        // Arrange
        var mediaImageId = Guid.CreateVersion7();
        var objectStore = MediaObjectStoreTestFactory.Create();
        objectStore.Seed("uploads/not-image.bin", [0x01, 0x02, 0x03], "application/octet-stream");
        var imageStore = new InMemoryPublicMediaImageStore(PublicMediaImageTestFactory.CreatePendingImage(mediaImageId, 3));
        var handler = new MediaImageOriginalStoredIntegrationHandler(objectStore, imageStore, new TestCatalogTourMutationLock());

        // Act
        await handler.Handle(
            new MediaImageOriginalStoredIntegrationEvent(
                Guid.CreateVersion7(),
                TimeProvider.System.GetUtcNow(),
                mediaImageId,
                "uploads/not-image.bin",
                1),
            TestContext.Current.CancellationToken);

        // Assert
        imageStore.Current.ProcessingStatus.ShouldBe(MediaImageProcessingStatus.Failed);
        imageStore.Current.ResponsiveVariants.Count.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_throws_with_media_image_ID_when_processed_ready_image_has_no_public_variants()
    {
        // Arrange
        var mediaImageId = Guid.CreateVersion7();
        var content = CatalogTestImages.CreateJpeg(100, 50);
        var objectStore = MediaObjectStoreTestFactory.Create();
        objectStore.Seed("uploads/tiny-original.jpg", content, "image/jpeg");
        var imageStore = new InMemoryPublicMediaImageStore(PublicMediaImageTestFactory.CreatePendingImage(mediaImageId, content.Length));
        var handler = new MediaImageOriginalStoredIntegrationHandler(objectStore, imageStore, new TestCatalogTourMutationLock());
        var notification = new MediaImageOriginalStoredIntegrationEvent(
            Guid.CreateVersion7(),
            TimeProvider.System.GetUtcNow(),
            mediaImageId,
            "uploads/tiny-original.jpg",
            1);

        // Act
        Func<Task> action = async () => await handler.Handle(notification, TestContext.Current.CancellationToken);

        // Assert
        var exception = await action.ShouldThrow<InvalidOperationException>();
        exception.Message.ShouldContain(mediaImageId.ToString(), StringComparison.Ordinal);
        exception.Message.ShouldContain("Processed media image", StringComparison.Ordinal);
        imageStore.Current.ProcessingStatus.ShouldBe(MediaImageProcessingStatus.Pending);
        var remainingObjectKey = objectStore.ObjectKeys.ShouldHaveSingleItem();
        remainingObjectKey.ShouldBe("uploads/tiny-original.jpg");
    }

    [Fact]
    public async Task Handle_deletes_stored_variants_when_metadata_persistence_fails()
    {
        // Arrange
        var mediaImageId = Guid.CreateVersion7();
        var content = CatalogTestImages.CreateJpeg(640, 320);
        var objectStore = MediaObjectStoreTestFactory.Create();
        objectStore.Seed("uploads/original.jpg", content, "image/jpeg");
        var imageStore = new ThrowingPublicMediaImageStore(
            PublicMediaImageTestFactory.CreatePendingImage(mediaImageId, content.Length),
            new InvalidOperationException("database unavailable"));
        var handler = new MediaImageOriginalStoredIntegrationHandler(objectStore, imageStore, new TestCatalogTourMutationLock());
        var notification = new MediaImageOriginalStoredIntegrationEvent(
            Guid.CreateVersion7(),
            TimeProvider.System.GetUtcNow(),
            mediaImageId,
            "uploads/original.jpg",
            1);

        // Act
        Func<Task> action = async () => await handler.Handle(notification, TestContext.Current.CancellationToken);

        // Assert
        await action.ShouldThrow<InvalidOperationException>();
        var remainingObjectKey = objectStore.ObjectKeys.ShouldHaveSingleItem();
        remainingObjectKey.ShouldBe("uploads/original.jpg");
    }

    [Fact]
    public async Task Handle_refuses_an_original_whose_image_metadata_does_not_exist()
    {
        // Arrange
        var content = CatalogTestImages.CreateJpeg(640, 320);
        var objectStore = MediaObjectStoreTestFactory.Create();
        objectStore.Seed("uploads/original.jpg", content, "image/jpeg");
        var other = PublicMediaImageTestFactory.CreatePendingImage(Guid.CreateVersion7(), content.Length);
        var imageStore = new InMemoryPublicMediaImageStore(other);
        var handler = new MediaImageOriginalStoredIntegrationHandler(objectStore, imageStore, new TestCatalogTourMutationLock());
        var notification = new MediaImageOriginalStoredIntegrationEvent(
            Guid.CreateVersion7(), TimeProvider.System.GetUtcNow(), Guid.CreateVersion7(), "uploads/original.jpg", 1);
        Func<Task> handle = async () => await handler.Handle(notification, TestContext.Current.CancellationToken);

        // Act
        var refused = await handle.ShouldThrow<InvalidOperationException>();

        // Assert
        refused.Message.ShouldBe("Media image metadata must exist before processing starts.");
        objectStore.ObjectKeys.ShouldHaveSingleItem().ShouldBe("uploads/original.jpg");
        imageStore.Current.ProcessingStatus.ShouldBe(MediaImageProcessingStatus.Pending);
    }

    [Fact]
    public async Task Handle_deletes_stored_variants_when_the_request_is_cancelled_while_saving_metadata()
    {
        // Arrange
        var mediaImageId = Guid.CreateVersion7();
        var content = CatalogTestImages.CreateJpeg(640, 320);
        var objectStore = MediaObjectStoreTestFactory.Create();
        objectStore.Seed("uploads/original.jpg", content, "image/jpeg");
        using var cancellation = new CancellationTokenSource();
        var imageStore = new CancelingPublicMediaImageStore(
            PublicMediaImageTestFactory.CreatePendingImage(mediaImageId, content.Length), cancellation);
        var handler = new MediaImageOriginalStoredIntegrationHandler(objectStore, imageStore, new TestCatalogTourMutationLock());
        var notification = new MediaImageOriginalStoredIntegrationEvent(
            Guid.CreateVersion7(), TimeProvider.System.GetUtcNow(), mediaImageId, "uploads/original.jpg", 1);
        Func<Task> handle = async () => await handler.Handle(notification, cancellation.Token);

        // Act
        await handle.ShouldThrow<OperationCanceledException>();

        // Assert
        objectStore.CallCount(ObjectStoreOperation.Put).ShouldBeGreaterThan(0);
        objectStore.ObjectKeys.ShouldHaveSingleItem().ShouldBe("uploads/original.jpg");
    }
}
