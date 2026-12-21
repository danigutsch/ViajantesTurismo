using System.Net.Http.Headers;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Endpoints;

/// <summary>Request bodies for the media endpoint tests.</summary>
internal static class MediaEndpointTestData
{
    /// <summary>The eight-byte PNG signature followed by bytes that are not an image.</summary>
    public static readonly byte[] PngSignatureOnly = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x00];

    /// <summary>Bytes that claim to be a PNG without carrying its signature.</summary>
    public static readonly byte[] NotAnImage = "plain text"u8.ToArray();

    /// <summary>Builds the address of a public rendition of an image.</summary>
    public static Uri PublicRendition(object imageId, string rendition) =>
        new($"/api/v1/public/catalog/media/{imageId}/{rendition}", UriKind.Relative);

    /// <summary>Builds the address of the management preview of an image rendition.</summary>
    public static Uri PreviewRendition(object imageId, string rendition) =>
        new($"/api/v1/catalog/media/images/{imageId}/preview/{rendition}", UriKind.Relative);

    /// <summary>Builds the address that drafts accessibility text for an image.</summary>
    public static Uri AccessibilityDraft(Guid imageId) =>
        new($"/api/v1/catalog/media/images/{imageId}/accessibility-draft", UriKind.Relative);

    /// <summary>Builds the address that reviews accessibility text of an image.</summary>
    public static Uri AccessibilityReview(Guid imageId) =>
        new($"/api/v1/catalog/media/images/{imageId}/accessibility-review", UriKind.Relative);

    /// <summary>Creates a multipart upload of a file named tour.png declared as PNG, with alternative text.</summary>
    public static MultipartFormDataContent CreatePngUpload(byte[] bytes)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        return new MultipartFormDataContent
        {
            { file, "file", "tour.png" },
            { new StringContent(Guid.CreateVersion7().ToString()), "imageId" },
            { new StringContent("Riders on a mountain pass"), "altText" }
        };
    }
}
