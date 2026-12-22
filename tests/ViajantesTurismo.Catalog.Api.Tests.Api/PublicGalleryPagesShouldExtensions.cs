namespace ViajantesTurismo.Catalog.Api.Tests.Api;

/// <summary>Assertions about what a public gallery read was served.</summary>
internal static class PublicGalleryPagesShouldExtensions
{
    /// <summary>Verifies that the index, the album and the page each succeeded and forbade caching.</summary>
    public static void ShouldHaveBeenServedUncached(this PublicGalleryPages pages)
    {
        foreach (var response in pages.Responses)
        {
            response.Status.ShouldBe(HttpStatusCode.OK);
            response.NoStore.ShouldBe(true);
        }
    }
}
