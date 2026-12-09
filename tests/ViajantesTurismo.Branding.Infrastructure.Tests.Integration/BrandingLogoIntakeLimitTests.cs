using ImageMagick;
using Microsoft.Extensions.Logging.Abstractions;
using SharedKernel.Results;
using SharedKernel.Testing;
using SharedKernel.Testing.MalwareScanning;

namespace ViajantesTurismo.Branding.Infrastructure.Tests.Integration;

/// <summary>Verifies the logo intake limits that only show after the upload passed its structure check.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
public sealed class BrandingLogoIntakeLimitTests
{
    [Fact]
    public async Task A_request_cancelled_while_the_scan_runs_propagates_the_cancellation()
    {
        // Arrange
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var scanner = new CancellingMalwareScanner(caller);
        var intake = new BrandingLogoIntake(scanner, NullLogger<BrandingLogoIntake>.Instance);
        using var upload = new MemoryStream(LogoImageBytes.Real(MagickFormat.Png));

        // Act
        Func<Task> act = async () => _ = await intake.Process(upload, "image/png", caller.Token);

        // Assert
        _ = await act.ShouldThrow<OperationCanceledException>();
        scanner.CallCount.ShouldBe(1);
    }

    [Fact]
    public async Task An_image_within_the_edge_limit_but_over_the_pixel_limit_is_refused_after_the_scan()
    {
        // Arrange
        var scanner = new TestMalwareScanner { ContentHandling = MalwareScanContentHandling.CaptureAndRestorePosition };
        var body = LogoImageBytes.Real(MagickFormat.Png, BrandingLogoLimits.MaxUploadEdgePixels);
        using var upload = new MemoryStream(body);

        // Act
        var result = await LogoIntakeHelpers.Create(scanner).Process(upload, "image/png", TestContext.Current.CancellationToken);

        // Assert
        body.Length.ShouldBeLessThanOrEqualTo(BrandingLogoLimits.MaxUploadBytes);
        result.Status.ShouldBe(ResultStatus.Invalid);
        LogoIntakeHelpers.ContentError(result).ShouldBe("Logo could not be decoded or exceeds the allowed image dimensions.");
        scanner.CallCount.ShouldBe(1);
    }
}
