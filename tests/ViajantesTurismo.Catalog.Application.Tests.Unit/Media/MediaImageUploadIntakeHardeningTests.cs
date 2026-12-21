using SharedKernel.MalwareScanning;
using ImageMagick;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

[Trait(TestTraitNames.AreaName, TestAreas.Catalog)]
[Trait(TestTraitNames.CapabilityName, TestTraits.MediaCapability)]
public sealed class MediaImageUploadIntakeHardeningTests
{
    [Theory]
    [InlineData("IMAGE/JPEG", "image/jpeg")]
    [InlineData(" Image/Jpeg ", "image/jpeg")]
    public async Task Accept_stores_the_canonical_content_type_instead_of_the_declared_string(string declared, string canonical)
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(320, 160), "photo.jpg", declared);

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Images.Current.ContentType.ShouldBe(canonical);
    }

    [Theory]
    [InlineData("photo.png", "image/png")]
    [InlineData("photo.webp", "image/webp")]
    [InlineData("photo.avif", "image/avif")]
    public async Task Accept_refuses_content_whose_signature_class_differs_from_the_declared_type_with_fixed_copy(
        string fileName, string declaredContentType)
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(320, 160), fileName, declaredContentType);

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBeRejectedWith("Content", "File signature does not match the allowed content type.");
        scenario.Scanner.CallCount.ShouldBe(1);
        scenario.ObjectStore.ObjectKeys.ShouldBeEmpty();
    }

    [Fact]
    public async Task Accept_refuses_a_file_that_only_starts_like_an_image()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        byte[] content = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01];
        var request = MediaIntakeScenario.Request(content);

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBeRejectedWith("Content", SharedKernel.UploadSanitizing.Images.ImageSanitizer.MalformedMessage);
        scenario.Scanner.CallCount.ShouldBe(1);
        scenario.ObjectStore.ObjectKeys.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(MalwareScanStatus.Rejected, ResultStatus.Invalid)]
    [InlineData(MalwareScanStatus.Failed, ResultStatus.Unavailable)]
    public async Task Accept_reads_the_content_only_for_the_fingerprint_and_the_scan_when_scan_refuses(
        MalwareScanStatus scanStatus,
        ResultStatus expected)
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        scenario.ScannerReturns(scanStatus);
        var content = CatalogTestImages.CreateJpeg(320, 160);
        using var stream = new TrackingReadStream(content, seekable: true) { MaxBytesPerRead = 5 };
        var request = MediaIntakeScenario.Request(content) with
        {
            Content = stream
        };

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(expected);
        scenario.Scanner.CallCount.ShouldBe(1);
        scenario.Scanner.LastScan.ShouldNotBeNull().Stream.ShouldBeSameAs(stream);
        stream.Position.ShouldBe(0);
        stream.IsDisposed.ShouldBeFalse();
        scenario.ShouldHaveStoredNothing();
    }

    [Fact]
    public async Task Accept_accepts_an_animated_webp_and_stores_its_canonical_type()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateAnimatedWebP(320, 160), "photo.webp", "image/webp");

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Images.Current.ContentType.ShouldBe("image/webp");
    }

    [Fact]
    public async Task Accept_accepts_a_still_png()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreatePng(320, 160), "photo.png", "image/png");

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Images.Current.ContentType.ShouldBe("image/png");
    }

    [Fact]
    public async Task Accept_accepts_a_still_avif_after_scanning()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        using var image = new MagickImage(MagickColors.Blue, 320, 160) { Format = MagickFormat.Avif };
        var request = MediaIntakeScenario.Request(image.ToByteArray(), "photo.avif", "image/avif");

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Scanner.CallCount.ShouldBe(1);
        scenario.Images.Current.ContentType.ShouldBe("image/avif");
    }

    [Fact]
    public async Task Accept_checks_the_avif_brands_after_scanning_a_candidate()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        byte[] content = [0, 0, 0, 16, .. "ftyp"u8, .. "mif1"u8, 0, 0, 0, 0];
        var request = MediaIntakeScenario.Request(content, "photo.avif", "image/avif");

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ShouldBeRejectedWith("Content", "File signature does not match the allowed content type.");
        scenario.Scanner.CallCount.ShouldBe(1);
        scenario.ObjectStore.ObjectKeys.ShouldBeEmpty();
        scenario.Images.Current.Id.ShouldBe(scenario.Original.Id);
    }

    [Fact]
    public async Task Accept_still_deletes_the_stored_object_when_the_request_is_cancelled_after_the_write()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        using var cancellation = new CancellationTokenSource();
        scenario.SavingImagesCancels(cancellation);
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(320, 160));

        // Act
        Func<Task> action = async () => await scenario.Intake.Accept(request, cancellation.Token);

        // Assert
        _ = await action.ShouldThrowAssignableTo<OperationCanceledException>();
        scenario.ObjectStore.ObjectKeys.ShouldBeEmpty();
    }

    [Fact]
    public async Task Accept_keeps_the_original_exception_when_the_compensating_delete_fails()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        scenario.ObjectStore.FailAlways(ObjectStoreOperation.Delete, new IOException("delete failed"));
        scenario.SavingImagesThrows(new InvalidOperationException("database unavailable"));
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(320, 160));

        // Act
        Func<Task> action = async () => await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        var thrown = await action.ShouldThrow<InvalidOperationException>();
        thrown.Message.ShouldBe("database unavailable");
        scenario.ObjectStore.CallCount(ObjectStoreOperation.Delete).ShouldBe(1);
    }

    [Fact]
    public async Task Accept_rejects_an_empty_media_image_ID_before_scanning_or_storage()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(320, 160)) with
        {
            MediaImageId = Guid.Empty
        };

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ShouldBeRejectedWith("imageId", "Media image id is required.");
        scenario.Scanner.CallCount.ShouldBe(0);
        scenario.ShouldHaveStoredNothing();
    }

    [Fact]
    public async Task Accept_returns_the_image_already_stored_for_an_identical_upload_without_storing_or_announcing_it_again()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        var existing = PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7());
        scenario.UploadWasAlreadyStored(existing);
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(320, 160));

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Ok);
        result.Value.Image.ShouldBeSameAs(existing);
        result.Value.OriginalStoredEvent.ShouldBeNull();
        result.Value.ScanVerdict.ShouldBe(UploadScanVerdict.Passed);
        var uploads = scenario.Uploads.ShouldNotBeNull();
        uploads.Fingerprints.ShouldHaveSingleItem().ShouldNotBeEmpty();
        uploads.SaveCount.ShouldBe(0);
        scenario.Outbox.Enqueued.ShouldBeEmpty();
        scenario.ObjectStore.ObjectKeys.ShouldBeEmpty();
    }

    [Fact]
    public async Task Accept_reports_a_repeat_when_the_stored_image_already_has_the_identifier()
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        var content = CatalogTestImages.CreateJpeg(320, 160);
        var imageId = Guid.CreateVersion7();
        scenario.UploadWasAlreadyStored(PublicMediaImageTestFactory.CreatePendingImage(imageId, content.Length));
        var request = MediaIntakeScenario.Request(content) with
        {
            MediaImageId = imageId
        };

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.ErrorDetails.ShouldBe(CreationResults.AlreadyCreated().ErrorDetails);
        scenario.Uploads.ShouldNotBeNull().SaveCount.ShouldBe(0);
        scenario.Outbox.Enqueued.ShouldBeEmpty();
        scenario.ObjectStore.ObjectKeys.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(1199, 8000, 40_000_000)]
    [InlineData(8000, 799, 40_000_000)]
    [InlineData(8000, 8000, 959_999)]
    public async Task Accept_rejects_an_identical_upload_whose_stored_image_exceeds_a_decoded_limit(int maxWidth, int maxHeight, long maxPixels)
    {
        // Arrange
        var scenario = new MediaIntakeScenario();
        var existing = PublicMediaImageTestFactory.CreateImage(Guid.CreateVersion7());
        scenario.UploadWasAlreadyStored(existing);
        scenario.ValidatesWith(new MediaUploadValidationOptions
        {
            MaxDecodedWidth = maxWidth,
            MaxDecodedHeight = maxHeight,
            MaxDecodedPixelCount = maxPixels
        });
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(320, 160));

        // Act
        var result = await scenario.Intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        existing.Dimensions.ShouldBe(new MediaImageDimensions(1200, 800));
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ShouldBeRejectedWith("Content", "Image content could not be decoded or exceeds the configured decoded image limits.");
        scenario.Uploads.ShouldNotBeNull().SaveCount.ShouldBe(0);
        scenario.Outbox.Enqueued.ShouldBeEmpty();
        scenario.ObjectStore.ObjectKeys.ShouldBeEmpty();
    }

    [Fact]
    public async Task Accept_propagates_a_cancellation_during_scanning_instead_of_reporting_the_scanner_as_unavailable()
    {
        // Arrange
        using var cancellation = new CancellationTokenSource();
        var scenario = new MediaIntakeScenario();
        scenario.ScannerCancels(cancellation);
        var request = MediaIntakeScenario.Request(CatalogTestImages.CreateJpeg(320, 160));
        Func<Task> accept = async () => await scenario.Intake.Accept(request, cancellation.Token);

        // Act
        var cancelled = await accept.ShouldThrow<OperationCanceledException>();

        // Assert
        cancelled.CancellationToken.ShouldBe(cancellation.Token);
        scenario.ShouldHaveStoredNothing();
    }
}
