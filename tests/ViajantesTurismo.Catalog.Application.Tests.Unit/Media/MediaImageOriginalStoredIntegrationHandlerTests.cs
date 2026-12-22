using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

public sealed class MediaImageOriginalStoredIntegrationHandlerTests
{
    [Fact]
    public async Task Handle_processes_original_into_deterministic_public_variants()
    {
        // Arrange
        var scenario = OriginalStoredScenario.WithJpegOriginal(640, 320);
        var notification = scenario.Notification();

        // Act
        await scenario.Handler.Handle(notification, TestContext.Current.CancellationToken);
        await scenario.Handler.Handle(notification, TestContext.Current.CancellationToken);

        // Assert
        scenario.Images.Current.ProcessingStatus.ShouldBe(MediaImageProcessingStatus.Ready);
        scenario.Images.Current.ResponsiveVariants.Count.ShouldBe(6);
        scenario.ObjectStore.ObjectKeys.Count.ShouldBe(9);
        scenario.ShouldHaveStoredVariant(1, "320-avif.avif");
        scenario.ShouldHaveStoredVariant(1, "640-jpeg.jpg");
        scenario.ObjectStore.ObjectKeys.ShouldNotContain($"media/{scenario.MediaImageId:N}/v1/960-jpeg.jpg");
        scenario.ShouldHaveStoredVariant(1, "thumb-webp.webp");
        scenario.ShouldHaveStoredVariant(1, "icon-ico.ico");
    }

    [Fact]
    public async Task Handle_stores_each_variant_from_a_read_only_stream_with_matching_bytes_and_length()
    {
        // Arrange
        var scenario = OriginalStoredScenario.WithJpegOriginal(640, 320);

        // Act
        await scenario.Handler.Handle(scenario.Notification(), TestContext.Current.CancellationToken);

        // Assert
        scenario.ObjectStore.Puts.Count.ShouldBe(8);
        foreach (var put in scenario.ObjectStore.Puts)
        {
            put.ContentStreamType.ShouldBe(typeof(ReadOnlyMemoryStream));
            put.ContentCanWrite.ShouldBeFalse();
            put.StartPosition.ShouldBe(0);
            put.BytesRead.ShouldBe(put.DeclaredLength);
            var putBytes = put.Content.ToArray();
            using var stored = await scenario.ObjectStore.OpenRead(put.ObjectKey, TestContext.Current.CancellationToken);
            using var storedBytes = new MemoryStream();
            await stored.Content.CopyToAsync(storedBytes, TestContext.Current.CancellationToken);
            storedBytes.ToArray().ShouldBe(putBytes);
        }

        foreach (var variant in scenario.Images.Current.ResponsiveVariants)
        {
            var put = scenario.ObjectStore.Puts.Where(candidate => candidate.ObjectKey == variant.ObjectKey).ShouldHaveSingleItem();
            variant.FileSizeBytes.ShouldBe(put.DeclaredLength);
        }
    }

    [Fact]
    public async Task Handle_reprocesses_ready_image_when_processing_version_changes()
    {
        // Arrange
        var scenario = OriginalStoredScenario.WithJpegOriginal(640, 320);

        // Act
        await scenario.Handler.Handle(scenario.Notification(1), TestContext.Current.CancellationToken);
        await scenario.Handler.Handle(scenario.Notification(2), TestContext.Current.CancellationToken);

        // Assert
        scenario.ShouldHaveStoredVariant(1, "640-jpeg.jpg");
        scenario.ShouldHaveStoredVariant(2, "640-jpeg.jpg");
        scenario.Images.Current.ResponsiveVariants.ShouldAllSatisfy(
            variant => variant.ObjectKey.Contains("/v2/", StringComparison.Ordinal).ShouldBe(true));
    }

    [Fact]
    public async Task Handle_keeps_ready_variants_when_reprocessing_fails()
    {
        // Arrange
        var scenario = OriginalStoredScenario.ReadyWithUnreadableOriginal();
        var existingVariant = scenario.Images.Current.ResponsiveVariants.ShouldHaveSingleItem();

        // Act
        await scenario.Handler.Handle(scenario.Notification(2), TestContext.Current.CancellationToken);

        // Assert
        scenario.Images.Current.ProcessingStatus.ShouldBe(MediaImageProcessingStatus.Ready);
        var currentVariant = scenario.Images.Current.ResponsiveVariants.ShouldHaveSingleItem();
        currentVariant.ObjectKey.ShouldBe(existingVariant.ObjectKey);
    }

    [Fact]
    public async Task Handle_marks_image_failed_when_the_original_cannot_be_decoded()
    {
        // Arrange
        var scenario = OriginalStoredScenario.WithUnreadableOriginal();

        // Act
        await scenario.Handler.Handle(scenario.Notification(), TestContext.Current.CancellationToken);

        // Assert
        scenario.Images.Current.ProcessingStatus.ShouldBe(MediaImageProcessingStatus.Failed);
        scenario.Images.Current.ResponsiveVariants.Count.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_throws_with_media_image_ID_when_processed_ready_image_has_no_public_variants()
    {
        // Arrange
        var scenario = OriginalStoredScenario.WithJpegOriginal(100, 50);
        var notification = scenario.Notification();

        // Act
        Func<Task> action = async () => await scenario.Handler.Handle(notification, TestContext.Current.CancellationToken);

        // Assert
        var exception = await action.ShouldThrow<InvalidOperationException>();
        exception.Message.ShouldContain(scenario.MediaImageId.ToString(), StringComparison.Ordinal);
        exception.Message.ShouldContain("Processed media image", StringComparison.Ordinal);
        scenario.Images.Current.ProcessingStatus.ShouldBe(MediaImageProcessingStatus.Pending);
        scenario.Images.Current.ResponsiveVariants.ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_keeps_stored_variants_for_the_next_delivery_when_metadata_persistence_fails()
    {
        // Arrange
        var scenario = OriginalStoredScenario.WithJpegOriginal(640, 320);
        scenario.SavingImagesThrows(new InvalidOperationException("database unavailable"));
        var notification = scenario.Notification();

        // Act
        Func<Task> action = async () => await scenario.Handler.Handle(notification, TestContext.Current.CancellationToken);

        // Assert
        await action.ShouldThrow<InvalidOperationException>();
        scenario.ShouldHaveStoredVariant(1, "640-jpeg.jpg");
    }

    [Fact]
    public async Task Handle_refuses_an_original_whose_image_metadata_does_not_exist()
    {
        // Arrange
        var scenario = OriginalStoredScenario.WithJpegOriginal(640, 320);
        var notification = scenario.Notification() with
        {
            MediaImageId = Guid.CreateVersion7()
        };
        Func<Task> handle = async () => await scenario.Handler.Handle(notification, TestContext.Current.CancellationToken);

        // Act
        var refused = await handle.ShouldThrow<InvalidOperationException>();

        // Assert
        refused.Message.ShouldBe("Media image metadata must exist before processing starts.");
        scenario.ObjectStore.ObjectKeys.ShouldHaveSingleItem().ShouldBe("uploads/original.jpg");
        scenario.Images.Current.ProcessingStatus.ShouldBe(MediaImageProcessingStatus.Pending);
    }

    [Fact]
    public async Task Handle_keeps_stored_variants_for_the_next_delivery_when_the_save_is_cancelled()
    {
        // Arrange
        var scenario = OriginalStoredScenario.WithJpegOriginal(640, 320);
        using var cancellation = new CancellationTokenSource();
        scenario.SavingImagesCancels(cancellation);
        var notification = scenario.Notification();
        Func<Task> handle = async () => await scenario.Handler.Handle(notification, cancellation.Token);

        // Act
        await handle.ShouldThrow<OperationCanceledException>();

        // Assert
        scenario.ShouldHaveStoredVariant(1, "640-jpeg.jpg");
    }
}
