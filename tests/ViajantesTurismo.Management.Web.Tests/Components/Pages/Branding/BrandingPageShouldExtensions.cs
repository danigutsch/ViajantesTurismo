using BrandingPage = ViajantesTurismo.Management.Web.Components.Pages.Branding.Branding;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Branding;

/// <summary>Assertions on the branding page.</summary>
internal static class BrandingPageShouldExtensions
{
    /// <summary>Asserts the live logo status announces exactly the given text.</summary>
    public static void ShouldShowLogoStatus(this IRenderedComponent<BrandingPage> cut, string status)
    {
        cut.Find("#branding-logo-status").TextContent.ShouldBe(status);
    }

    /// <summary>Asserts the logo error message is exactly the given text.</summary>
    public static void ShouldShowLogoError(this IRenderedComponent<BrandingPage> cut, string message)
    {
        cut.Find("#branding-logo-error").TextContent.ShouldBe(message);
    }

    /// <summary>Asserts the danger alert tells the reader the branding could not be saved.</summary>
    public static void ShouldSayBrandingCouldNotBeSaved(this IRenderedComponent<BrandingPage> cut)
    {
        cut.Find(".alert-danger").TextContent.ShouldContain("couldn't save branding", StringComparison.Ordinal);
    }
}
