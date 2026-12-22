namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Named files for the image upload queue.</summary>
internal static class UploadQueueFiles
{
    /// <summary>A one-byte JPEG named mountains.jpg, then a one-byte PNG named river.png.</summary>
    public static (FakeBrowserFile First, FakeBrowserFile Second) MountainsAndRiver() =>
        (new FakeBrowserFile([0x01], "mountains.jpg", "image/jpeg"), new FakeBrowserFile([0x01], "river.png", "image/png"));
}
