namespace ViajantesTurismo.AppHost.Tests.Management.Browser;

/// <summary>Assertions on what a browser journey made <see cref="FakeCatalogBrowserApiClient" /> do.</summary>
internal static class CatalogBrowserApiClientShouldExtensions
{
    /// <summary>Asserts that the browser has not yet sent an image upload to the fake.</summary>
    /// <param name="catalog">The fake Catalog client of the journey.</param>
    public static void ShouldNotHaveStartedAnUpload(this FakeCatalogBrowserApiClient catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        catalog.UploadStarted.IsCompleted.ShouldBeFalse();
    }
}
