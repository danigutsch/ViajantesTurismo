namespace ViajantesTurismo.Catalog.Api.Tests.Api;

/// <summary>Assertions about what a Branding logo upload left in the store.</summary>
internal static class BrandingLogoStoreShouldExtensions
{
    /// <summary>Verifies that the store holds no logo and was never written to.</summary>
    public static void ShouldHoldNoLogo(this TestBrandingSettingsStore store)
    {
        store.Logos.ShouldBeEmpty();
        store.WriteCount.ShouldBe(0);
    }
}
