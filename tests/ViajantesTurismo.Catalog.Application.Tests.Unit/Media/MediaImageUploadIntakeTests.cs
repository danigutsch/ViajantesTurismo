using SharedKernel.MalwareScanning;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Contracts.IntegrationEvents.Media;
using ViajantesTurismo.Catalog.Domain.Media;
using SharedKernel.Results;
using SharedKernel.Testing;
using SharedKernel.Testing.Logging;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

public sealed class MediaImageUploadIntakeTests
{
    [Fact]
    [Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
    public async Task Accept_does_not_log_raw_scanner_messages()
    {
        // Arrange
        const string scannerMessage = "traveler@example.com in media/customer/private-image.jpg";
        var logger = new RecordingLogger<MediaImageUploadIntake>();
        var scenario = new MediaIntakeScenario();
        scenario.ScannerReturns(MalwareScanStatus.Rejected);
        scenario.LogsTo(logger);
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(320, 160));

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        var message = logger.Records.Select(record => record.Message).ShouldHaveSingleItem();
        message.ShouldContain(nameof(UploadScanVerdict.Rejected), StringComparison.Ordinal);
        message.ShouldNotContain(scannerMessage, StringComparison.Ordinal);
        logger.Records.SelectMany(record => record.State).ShouldNotContain(value => string.Equals(value.Value as string, scannerMessage, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Accept_logs_the_scan_status_when_the_scanner_message_is_missing()
    {
        // Arrange
        var logger = new RecordingLogger<MediaImageUploadIntake>();
        var scenario = new MediaIntakeScenario();
        scenario.ScannerReturns(MalwareScanStatus.Rejected);
        scenario.LogsTo(logger);
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(320, 160));

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        var message = logger.Records.Select(record => record.Message).ShouldHaveSingleItem();
        message.ShouldContain(nameof(UploadScanVerdict.Rejected), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Accept_stores_metadata_with_generated_object_key_when_scan_passes()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        scenario.RunsAt(new FakeTimeProvider(new DateTimeOffset(2030, 2, 3, 14, 0, 0, TimeSpan.Zero)));
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(640, 320), "client-photo.jpg", "image/jpeg");
        var mediaImageId = request.MediaImageId;

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBe(true);
        result.Value.ScanVerdict.ShouldBe(UploadScanVerdict.Passed);
        scenario.Images.Current.Id.ShouldBe(mediaImageId);
        scenario.Images.Current.ProcessingStatus.ShouldBe(MediaImageProcessingStatus.Pending);
        scenario.Images.Current.Dimensions.Width.ShouldBe(640);
        scenario.Images.Current.Dimensions.Height.ShouldBe(320);
        var storedObjectKey = scenario.ObjectStore.ObjectKeys.ShouldHaveSingleItem();
        storedObjectKey.ShouldStartWith($"media/{mediaImageId:N}/original-", StringComparison.Ordinal);
        storedObjectKey.ShouldEndWith(".jpg", StringComparison.Ordinal);
        scenario.ObjectStore.ObjectKeys.ShouldNotContain("client-photo.jpg");
        var originalStored = result.Value.OriginalStoredEvent.ShouldNotBeNull();
        originalStored.SourceObjectKey.ShouldBe(storedObjectKey);
        originalStored.OccurredAt.ShouldBe(new DateTimeOffset(2030, 2, 3, 14, 0, 0, TimeSpan.Zero));
        scenario.Scanner.LastScan.ShouldNotBeNull();
    }

    [Fact]
    public async Task Accept_uses_a_distinct_original_object_key_for_each_upload_attempt()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        var content = CatalogTestImages.CreateJpeg(320, 160);
        var request = MediaIntakeScenario.Request(content);

        // Act
        var first = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);
        var retry = await scenario.Intake.Accept(request with
        {
            MediaImageId = Guid.CreateVersion7(),
            Content = new MemoryStream(content)
        }, TestContext.Current.CancellationToken);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        retry.IsSuccess.ShouldBeTrue();
        first.Value.Image.SourceObjectKey.ShouldNotBe(retry.Value.Image.SourceObjectKey);
        scenario.ObjectStore.ObjectKeys.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Accept_allows_disabled_scanner_for_development_intake()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        scenario.ScannerReturns(MalwareScanStatus.Disabled);
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(320, 160));

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBe(true);
        result.Value.ScanVerdict.ShouldBe(UploadScanVerdict.Disabled);
        scenario.Images.Current.Id.ShouldBe(request.MediaImageId);
    }

    [Fact]
    public async Task Accept_enqueues_original_stored_event_with_media_metadata()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(320, 160));

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var integrationEvent = scenario.Outbox.Enqueued.ShouldHaveSingleItem().IntegrationEvent.ShouldBeOfType<MediaImageOriginalStoredIntegrationEvent>();
        integrationEvent.MediaImageId.ShouldBe(request.MediaImageId);
        var originalStored = result.Value.OriginalStoredEvent.ShouldNotBeNull();
        integrationEvent.SourceObjectKey.ShouldBe(originalStored.SourceObjectKey);
    }

    [Fact]
    public async Task Accept_deletes_stored_object_when_metadata_validation_fails()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(320, 160)) with
        {
            TourLinks = []
        };

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBe(true);
        scenario.ShouldHaveStoredNothing();
    }

    [Fact]
    public async Task Accept_deletes_stored_object_when_metadata_persistence_fails()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        scenario.SavingImagesThrows(new InvalidOperationException("database unavailable"));
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(320, 160));

        // Act
        Func<Task> action = async () => await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        await action.ShouldThrow<InvalidOperationException>();
        scenario.ObjectStore.ObjectKeys.ShouldBeEmpty();
    }

    [Fact]
    public async Task Accept_returns_a_retryable_conflict_when_gallery_placement_is_taken_concurrently()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        scenario.SavingImagesThrows(new MediaGalleryPlacementConflictException());
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(320, 160));

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.ObjectStore.ObjectKeys.ShouldBeEmpty();
    }

    [Fact]
    public async Task Accept_rejects_upload_when_scanner_rejects()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        scenario.ScannerReturns(MalwareScanStatus.Rejected);
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(320, 160));

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBeRejectedWith("Status", "Media upload did not pass security scanning.");
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("Media upload is invalid.");
        scenario.ShouldHaveStoredNothing();
    }

    [Fact]
    public async Task Accept_fails_closed_when_scanner_is_unavailable()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        scenario.ScannerReturns(MalwareScanStatus.Failed);
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(320, 160));

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBeScannerUnavailable();
        scenario.ShouldHaveStoredNothing();
    }

    [Fact]
    public async Task Accept_fails_closed_when_scanner_throws()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        scenario.ScannerThrows(new TimeoutException("scanner timeout"));
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(320, 160));

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBeScannerUnavailable();
        scenario.ShouldHaveStoredNothing();
    }

    [Fact]
    public async Task Accept_fails_closed_when_scanner_throws_an_unexpected_exception()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        scenario.ScannerThrows(new FormatException("scanner crashed"));
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(320, 160));

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBeScannerUnavailable();
        scenario.ShouldHaveStoredNothing();
    }

    [Fact]
    public async Task Accept_rejects_oversized_uploads_before_scanning_or_metadata()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        scenario.ValidatesWith(new MediaUploadValidationOptions { MaxLengthBytes = 3 });
        var request = MediaIntakeScenario.Request([0xFF, 0xD8, 0xFF, 0x00]);

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBe(true);
        scenario.Scanner.CallCount.ShouldBe(0);
        scenario.ShouldHaveStoredNothing();
    }

    [Fact]
    public async Task Accept_rejects_length_mismatch_before_scanning_or_metadata()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        var content = CatalogTestImages.CreateJpeg(320, 160);
        var request = MediaIntakeScenario.Request(content) with
        {
            Length = content.Length + 1
        };

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBe(true);
        scenario.Scanner.CallCount.ShouldBe(0);
        scenario.ShouldHaveStoredNothing();
    }

    [Fact]
    public async Task Accept_rejects_path_like_file_names_before_scanning_or_metadata()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(320, 160), "../photo.jpg", "image/jpeg");

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBe(true);
        scenario.Scanner.CallCount.ShouldBe(0);
        scenario.ShouldHaveStoredNothing();
    }

    [Fact]
    public async Task Accept_rejects_malformed_images_before_metadata_is_created()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        var request = MediaIntakeScenario.Request([0xFF, 0xD8, 0xFF, 0x00]);

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBe(true);
        scenario.Images.Current.Id.ShouldBe(scenario.Original.Id);
        scenario.Scanner.CallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Accept_rejects_decoded_images_over_configured_limits()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        scenario.ValidatesWith(new MediaUploadValidationOptions { MaxDecodedWidth = 100 });
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(320, 160));

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBe(true);
        scenario.Images.Current.Id.ShouldBe(scenario.Original.Id);
        scenario.Scanner.CallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Accept_refuses_an_image_narrower_than_the_smallest_public_size()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(ContractConstants.MinMediaImageWidth - 1, 400));

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBeRejectedWith("Content", "Image must be at least 320 pixels wide.");
        scenario.Images.Current.Id.ShouldBe(scenario.Original.Id);
    }

    [Fact]
    public async Task Accept_takes_an_image_as_wide_as_the_smallest_public_size()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(ContractConstants.MinMediaImageWidth, 400));

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Images.Current.Id.ShouldBe(request.MediaImageId);
    }

    [Fact]
    public async Task Accept_propagates_cancellation_during_bounded_buffering_without_scanning_or_persistence()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        var content = CatalogTestImages.CreateJpeg(320, 160);
        using var stream = new GatedCountingReadStream(content);
        var request = MediaIntakeScenario.Request(content) with
        {
            Content = stream
        };
        using var requestCancellation = new CancellationTokenSource();

        // Act
        var accept = scenario.Intake.Accept(request, requestCancellation.Token).AsTask();
        await stream.ReadStarted.WaitAsync(TestContext.Current.CancellationToken);
        await requestCancellation.CancelAsync();
        Func<Task> action = async () => await accept;

        // Assert
        _ = await action.ShouldThrow<TaskCanceledException>();
        scenario.Scanner.CallCount.ShouldBe(0);
        stream.BytesRead.ShouldBe(0);
        scenario.ShouldHaveStoredNothing();
    }

    [Fact]
    public async Task Accept_passes_a_seekable_upload_through_to_the_scanner_and_the_store_from_position_zero()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        scenario.ObjectStoreDiscardsWrites();
        var content = CatalogTestImages.CreateJpeg(320, 160);
        using var stream = new GatedCountingReadStream(content);
        stream.Release();
        var request = MediaIntakeScenario.Request(content) with
        {
            Content = stream
        };

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Scanner.CallCount.ShouldBe(1);
        scenario.Scanner.LastScan.ShouldNotBeNull().Stream.ShouldBeSameAs(stream);
        var write = scenario.ObjectStore.Puts.ShouldHaveSingleItem();
        write.StartPosition.ShouldBe(0);
        write.BytesRead.ShouldBe(content.LongLength);
        write.DeclaredLength.ShouldBe(content.LongLength);
        stream.CanRead.ShouldBeTrue();
    }

    [Fact]
    public async Task Accept_buffers_a_slow_non_seekable_upload_chunk_by_chunk_and_scans_only_after_the_last_chunk()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        var content = CatalogTestImages.CreateJpeg(320, 160);
        using var stream = new GatedChunkReadStream(content, 300);
        var request = MediaIntakeScenario.Request(content) with
        {
            Content = stream
        };
        var chunkReads = (content.Length + 299) / 300;

        // Act
        var accept = scenario.Intake.Accept(request, TestContext.Current.CancellationToken).AsTask();
        for (var i = 0; i < chunkReads; i++)
        {
            await stream.WaitForPendingRead(TestContext.Current.CancellationToken);
            scenario.Scanner.CallCount.ShouldBe(0);
            stream.ReleaseRead();
        }

        await stream.WaitForPendingRead(TestContext.Current.CancellationToken);
        stream.ReleaseRead();
        var result = await accept;

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Scanner.CallCount.ShouldBe(1);
        scenario.Scanner.LastScan.ShouldNotBeNull().Stream.ShouldNotBeSameAs(stream);
        stream.BytesRead.ShouldBe(content.LongLength);
        stream.LargestRequestedRead.ShouldBeLessThanOrEqualTo(128 * 1024);
    }

    [Fact]
    public async Task Accept_accepts_a_non_seekable_upload_exactly_at_the_size_limit()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        var content = CatalogTestImages.CreateJpeg(320, 160);
        scenario.ValidatesWith(new MediaUploadValidationOptions { MaxLengthBytes = content.Length });
        using var stream = new GatedChunkReadStream(content, 4096);
        stream.ReleaseAll();
        var request = MediaIntakeScenario.Request(content) with
        {
            Content = stream
        };

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Scanner.CallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Accept_rejects_a_non_seekable_upload_one_byte_over_the_limit_without_scanning_even_when_the_declared_length_is_within_it()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        var content = CatalogTestImages.CreateJpeg(320, 160);
        scenario.ValidatesWith(new MediaUploadValidationOptions { MaxLengthBytes = content.Length - 1 });
        using var stream = new GatedChunkReadStream(content, 4096);
        stream.ReleaseAll();
        var request = MediaIntakeScenario.Request(content) with
        {
            Content = stream,
            Length = content.Length - 1
        };

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Scanner.CallCount.ShouldBe(0);
        scenario.ShouldHaveStoredNothing();
    }

    [Fact]
    public async Task Accept_rejects_a_declared_length_smaller_than_the_received_bytes_before_scanning_or_metadata()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        var content = CatalogTestImages.CreateJpeg(320, 160);
        using var stream = new GatedChunkReadStream(content, 4096);
        stream.ReleaseAll();
        var request = MediaIntakeScenario.Request(content) with
        {
            Content = stream,
            Length = content.Length - 1
        };

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Scanner.CallCount.ShouldBe(0);
        scenario.ShouldHaveStoredNothing();
    }

    [Fact]
    public async Task Accept_cancels_a_slow_upload_after_partial_data_without_scanning_or_persistence()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        var content = CatalogTestImages.CreateJpeg(320, 160);
        using var stream = new GatedChunkReadStream(content, 300);
        var request = MediaIntakeScenario.Request(content) with
        {
            Content = stream
        };
        using var requestCancellation = new CancellationTokenSource();

        // Act
        var accept = scenario.Intake.Accept(request, requestCancellation.Token).AsTask();
        await stream.WaitForPendingRead(TestContext.Current.CancellationToken);
        stream.ReleaseRead();
        await stream.WaitForPendingRead(TestContext.Current.CancellationToken);
        await requestCancellation.CancelAsync();
        Func<Task> action = async () => await accept;

        // Assert
        _ = await action.ShouldThrowAssignableTo<OperationCanceledException>();
        scenario.Scanner.CallCount.ShouldBe(0);
        stream.BytesRead.ShouldBe(300);
        scenario.ShouldHaveStoredNothing();
    }

    [Fact]
    public async Task Accept_reports_the_scanner_rejection_instead_of_a_decode_failure_when_the_content_is_malformed()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        scenario.ScannerReturns(MalwareScanStatus.Rejected);
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(320, 160)[..64]);

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBeRejectedWith("Status", "Media upload did not pass security scanning.");
        scenario.Scanner.CallCount.ShouldBe(1);
    }
}
