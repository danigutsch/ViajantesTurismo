using ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;
using UploadImage = ViajantesTurismo.Management.Web.Components.Pages.Catalog.UploadImage;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.RepeatedCreates;

/// <summary>Uploads an image whose reply is lost.</summary>
internal static class ImageUploadRepeatedCreateActions
{
    /// <summary>Stores the image with a description, and answers every later upload as a repeat.</summary>
    public static async Task LoseReply(IRenderedComponent<UploadImage> cut, FakeCatalogToursApiClient catalogApi)
    {
        catalogApi.UploadTourImageHandler = (_, request, _, _) =>
        {
            catalogApi.UploadTourImageHandler = null;
            catalogApi.StoredImage = new CatalogMediaImageDto
            {
                Id = request.ImageId,
                AltText = request.AltText,
                ResponsiveVariants = []
            };
            throw new HttpRequestException("The reply was lost.");
        };
        await cut.InvokeAsync(() => cut.FindComponent<InputFile>().Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs([TestBrowserFiles.TourImage()])));
        await cut.Find("#altText").ChangeAsync("Cyclists on a mountain pass.");
        await cut.Find("form").SubmitAsync();
    }
}
