using BrandingPage = ViajantesTurismo.Management.Web.Components.Pages.Branding.Branding;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Branding;

/// <summary>Uses the branding page as an administrator does.</summary>
internal static class BrandingPageDriver
{
    /// <summary>Renders the page and waits until the default settings are in the form.</summary>
    public static IRenderedComponent<BrandingPage> OpenBranding(this BunitContext context)
    {
        var cut = context.Render<BrandingPage>();
        cut.WaitForState(() => cut.Find("#branding-primary-color").GetAttribute("value") == "#0F766E");
        return cut;
    }

    /// <summary>Chooses a PNG logo file, which the page uploads at once.</summary>
    public static void UploadLogo(this IRenderedComponent<BrandingPage> cut, byte[] content) =>
        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(content, "logo.png", contentType: "image/png"));
}
