using Microsoft.AspNetCore.Components.Web;
using PhotoCredits = ViajantesTurismo.Management.Web.Components.Pages.Catalog.PhotoCredits;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Uses the photo credits page as an administrator does.</summary>
internal static class PhotoCreditsPageDriver
{
    /// <summary>Renders the credits page of a new tour.</summary>
    public static IRenderedComponent<PhotoCredits> OpenPhotoCredits(this BunitContext context) =>
        context.Render<PhotoCredits>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));

    /// <summary>Renders the credits page and opens the credit of its first photo.</summary>
    public static async Task<IRenderedComponent<PhotoCredits>> OpenFirstPhotoCredit(this BunitContext context)
    {
        var cut = context.OpenPhotoCredits();
        await cut.Find("li button").ClickAsync(new MouseEventArgs());
        return cut;
    }

    /// <summary>Opens the credit of the first photo and types <paramref name="creatorName" /> as its creator.</summary>
    public static async Task<IRenderedComponent<PhotoCredits>> OpenFirstPhotoCreditWithCreator(this BunitContext context, string creatorName)
    {
        var cut = await context.OpenFirstPhotoCredit();
        await cut.Find("#creatorName").ChangeAsync(creatorName);
        return cut;
    }

    /// <summary>Stores a recorded, not yet approved credit that names only its creator.</summary>
    public static void StoreRecorded(this FakePhotoCreditsApiClient credits, Guid imageId, string creatorName) =>
        credits.Store(imageId, CatalogPhotoCreditStatus.Recorded, new CatalogPhotoCreditDto { CreatorName = creatorName });
}
