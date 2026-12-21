using Microsoft.AspNetCore.Components;
using ViajantesTurismo.Management.Web.Components.Pages.Catalog;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Uses the gallery editor page as an editor does.</summary>
internal static class GalleryEditorPage
{
    /// <summary>Renders the editor of <paramref name="tourId" />, or of a new tour.</summary>
    public static IRenderedComponent<EditGallery> RenderGalleryEditor(this BunitContext context, Guid? tourId = null) =>
        context.Render<EditGallery>(parameters => parameters.Add(page => page.Id, tourId ?? Guid.CreateVersion7()));

    /// <summary>Moves the same page instance to the gallery of <paramref name="tourId" />.</summary>
    public static async Task ShowTour(this IRenderedComponent<EditGallery> page, Guid tourId) =>
        await page.InvokeAsync(() => page.Instance.SetParametersAsync(
            ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(EditGallery.Id)] = tourId })));

    /// <summary>The only Save gallery button.</summary>
    public static AngleSharp.Dom.IElement SaveButton(this IRenderedComponent<EditGallery> page) =>
        page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Save gallery");

    /// <summary>The only Refresh gallery button.</summary>
    public static AngleSharp.Dom.IElement RefreshButton(this IRenderedComponent<EditGallery> page) =>
        page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Refresh gallery");
}
