using Microsoft.Playwright;

namespace ViajantesTurismo.AppHost.Tests.Management.Browser;

/// <summary>Locators of the Catalog image upload page.</summary>
internal static class CatalogImageUploadPage
{
    /// <summary>Gets the list of images that are queued for upload.</summary>
    /// <param name="page">The upload page.</param>
    public static ILocator SelectedImages(this IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        return page.GetByRole(AriaRole.List, new PageGetByRoleOptions { Name = "Selected images" });
    }
}
