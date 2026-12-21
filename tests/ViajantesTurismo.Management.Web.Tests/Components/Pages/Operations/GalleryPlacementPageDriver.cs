using Microsoft.AspNetCore.Components;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>Fills in the Gallery placement lookup form.</summary>
internal static class GalleryPlacementPageDriver
{
    /// <summary>Enters a tour and placement sequence.</summary>
    public static async Task Select(this IRenderedComponent<GalleryPlacementOperations> page, string tour, string sequence)
    {
        await page.Find("#gallery-status-tour").ChangeAsync(new ChangeEventArgs { Value = tour });
        await page.Find("#gallery-status-sequence").ChangeAsync(new ChangeEventArgs { Value = sequence });
    }
}
