using ImageMagick;
using SharedKernel.MalwareScanning;
using SharedKernel.Results;
using SharedKernel.Testing;
using SharedKernel.Testing.MalwareScanning;

namespace ViajantesTurismo.Branding.Infrastructure.Tests.Integration;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
public sealed class BrandingLogoIntakeOutcomeTests
{
    [Fact]
    public async Task A_declared_webp_image_is_accepted_and_stored_as_webp()
    {
        // Arrange
        var scanner = new TestMalwareScanner { ContentHandling = MalwareScanContentHandling.CaptureAndRestorePosition };
        var body = LogoImageBytes.Real(MagickFormat.WebP);

        // Act
        var result = await LogoIntakeHelpers.Create(scanner).Process(new MemoryStream(body), "image/webp", TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ContentType.ShouldBe("image/webp");
        result.Value.Content.Length.ShouldBeInRange(1, BrandingLogoLimits.MaxEncodedBytes);
        scanner.CallCount.ShouldBe(1);
    }

    [Fact]
    public async Task A_scan_that_could_not_decide_returns_unavailable_instead_of_accepting_the_image()
    {
        // Arrange
        var scanner = new TestMalwareScanner { Result = MalwareScanResult.Failed, ContentHandling = MalwareScanContentHandling.CaptureAndRestorePosition };
        var body = LogoImageBytes.Real(MagickFormat.Png);

        // Act
        var result = await LogoIntakeHelpers.Create(scanner).Process(new MemoryStream(body), "image/png", TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Unavailable);
        scanner.CallCount.ShouldBe(1);
    }
}
