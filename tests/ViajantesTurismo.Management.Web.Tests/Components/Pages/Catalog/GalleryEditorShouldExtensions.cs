using ViajantesTurismo.Management.Web.Components.Pages.Catalog;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Assertions on the gallery editor and on what it sends.</summary>
internal static class GalleryEditorShouldExtensions
{
    /// <summary>Asserts the editor shows <paramref name="alert" /> and offers no form to edit.</summary>
    public static void ShouldBeClosedBecause(this IRenderedComponent<EditGallery> page, string alert)
    {
        page.Find("[role='alert']").TextContent.ShouldBe(alert);
        page.FindAll("fieldset").ShouldBeEmpty();
    }

    /// <summary>Asserts one placement was queued, with exactly <paramref name="photoIds" /> and no cover.</summary>
    public static void ShouldHaveQueuedWithoutCover(this FakeGalleryEditorApiClient catalog, params Guid[] photoIds)
    {
        var queued = catalog.PlacementRequests.ShouldHaveSingleItem();
        queued.PhotoIds.ShouldBe(photoIds);
        queued.CoverId.ShouldBeNull();
    }
}
