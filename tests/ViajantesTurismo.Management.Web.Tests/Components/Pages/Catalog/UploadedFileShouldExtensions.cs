namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Assertions on the browser files that an upload page was given.</summary>
internal static class UploadedFileShouldExtensions
{
    /// <summary>Asserts the page never opened a stream of the file.</summary>
    public static void ShouldNotHaveBeenOpened(this FakeBrowserFile file) =>
        file.MaximumAllowedSize.ShouldBeNull();
}
