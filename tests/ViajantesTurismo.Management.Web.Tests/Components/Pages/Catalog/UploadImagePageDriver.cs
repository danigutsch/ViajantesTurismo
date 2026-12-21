using UploadImage = ViajantesTurismo.Management.Web.Components.Pages.Catalog.UploadImage;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Uses the image upload page as an editor does.</summary>
internal static class UploadImagePageDriver
{
    /// <summary>Renders the upload page of a new tour.</summary>
    public static IRenderedComponent<UploadImage> OpenUploadPage(this BunitContext context) =>
        context.Render<UploadImage>(parameters => parameters.Add(component => component.Id, Guid.CreateVersion7()));

    /// <summary>Selects the files in the file input.</summary>
    public static async Task SelectFiles(this IRenderedComponent<UploadImage> page, params FakeBrowserFile[] files) =>
        await page.InvokeAsync(() => page.FindComponent<InputFile>().Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs(files)));

    /// <summary>Selects one tour image and describes it, leaving the form ready to submit.</summary>
    public static async Task SelectDescribedImage(this IRenderedComponent<UploadImage> page, FakeBrowserFile? file = null)
    {
        await page.SelectFiles(file ?? TestBrowserFiles.TourImage());
        await page.Find("#altText").ChangeAsync("Cyclists on a mountain pass.");
    }

    /// <summary>Selects two images and describes both, leaving the form ready to submit.</summary>
    public static async Task SelectDescribedPair(this IRenderedComponent<UploadImage> page, FakeBrowserFile first, FakeBrowserFile second)
    {
        await page.SelectFiles(first, second);
        await page.Find("#altText").ChangeAsync("Mountain pass");
        await page.Find("#altText-1").ChangeAsync("Quiet river");
    }

    /// <summary>Activates the cancel button of the selected tour image.</summary>
    public static async Task CancelTourImageUpload(this IRenderedComponent<UploadImage> page) =>
        await page.Find("button[aria-label='Cancel upload of tour-image.jpg']").ClickAsync();
}
