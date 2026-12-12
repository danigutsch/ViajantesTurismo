using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.ApplicationRules;

/// <summary>Verifies what the upload intake hands to the scanner and which metric dimensions it accepts.</summary>
[Trait(SharedKernel.Testing.TestTraitNames.CapabilityName, TestTraits.MediaCapability)]
public sealed class MediaImageUploadContractTests
{
    [Fact]
    public async Task Scanner_receives_the_canonical_content_type_and_the_received_length()
    {
        // Arrange
        var content = CatalogTestImages.CreateJpeg(320, 160);
        var scanner = new StubMediaUploadScanner(new MediaUploadScanResult(MediaUploadScanStatus.Rejected));
        var existing = PublicMediaImageTestFactory.CreatePendingImage(Guid.CreateVersion7(), 1);
        var intake = IntakeTestSetup.CreateIntake(MediaObjectStoreTestFactory.Create(), new InMemoryPublicMediaImageStore(existing), scanner);
        var request = IntakeTestSetup.CreateRequest(content, "ride.jpg", " IMAGE/JPEG ");

        // Act
        var result = await intake.Accept(request, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        var scanned = scanner.LastRequest.ShouldNotBeNull();
        scanned.ContentType.ShouldBe("image/jpeg");
        scanned.Length.ShouldBe(content.Length);
        scanned.ObjectKey.ShouldEndWith(".jpg", StringComparison.Ordinal);
    }

    [Fact]
    public void Upload_metrics_reject_an_outcome_outside_the_bounded_set()
    {
        // Act
        var record = () => MediaImageUploadMetrics.RecordAttempt((MediaImageUploadMetrics.Outcome)999);

        // Assert
        record.ShouldThrow<ArgumentOutOfRangeException>().ParamName.ShouldBe("outcome");
    }

    [Fact]
    public void Upload_metrics_reject_a_stage_outside_the_bounded_set()
    {
        // Act
        var record = () => MediaImageUploadMetrics.RecordStage((MediaImageUploadMetrics.Stage)999, 0);

        // Assert
        record.ShouldThrow<ArgumentOutOfRangeException>().ParamName.ShouldBe("stage");
    }
}
