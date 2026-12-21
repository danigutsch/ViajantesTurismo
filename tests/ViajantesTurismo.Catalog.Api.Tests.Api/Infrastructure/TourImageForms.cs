using System.Net.Http.Headers;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>Named multipart bodies for the Catalog tour image upload.</summary>
internal static class TourImageForms
{
    /// <summary>Creates a form with the image as <c>tour.png</c>, a new image identifier and the alternative text.</summary>
    public static MultipartFormDataContent WithAltText(byte[] image, string altText)
    {
        var form = WithoutMetadata(image);
        form.Add(new StringContent(Guid.CreateVersion7().ToString()), "imageId");
        form.Add(new StringContent(altText), "altText");
        return form;
    }

    /// <summary>Creates a form that carries only the image as <c>tour.png</c>.</summary>
    public static MultipartFormDataContent WithoutMetadata(byte[] image)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(image);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(file, "file", "tour.png");
        return form;
    }
}
