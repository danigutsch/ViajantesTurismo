using SharedKernel.Testing.MalwareScanning;

namespace ViajantesTurismo.Catalog.Api.Tests.Api;

/// <summary>Assertions about what a Branding logo upload over Kestrel left behind.</summary>
internal static class BrandingLogoKestrelScenarioShouldExtensions
{
    /// <summary>Verifies that the scanner was never called and that the store holds no logo and was never written to.</summary>
    public static void ShouldHaveScannedNothingAndStoredNoLogo(this BrandingLogoKestrelScenario scenario, TestMalwareScanner scanner)
    {
        scanner.CallCount.ShouldBe(0);
        scenario.Store.ShouldHoldNoLogo();
    }
}
