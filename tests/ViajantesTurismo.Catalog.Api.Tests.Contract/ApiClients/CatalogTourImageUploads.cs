using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Contracts.Http;

namespace ViajantesTurismo.Catalog.Api.Tests.Contract.ApiClients;

/// <summary>Builds the tour image uploads and the image streams that the upload transport tests send.</summary>
internal static class CatalogTourImageUploads
{
    /// <summary>The text of the file that <see cref="SeekableContent" /> holds.</summary>
    public const string SeekableContentText = "image-bytes";

    /// <summary>The message of the failure that <see cref="UnreadableContent" /> throws.</summary>
    public const string ReadFailureMessage = "The selected image could not be read.";

    /// <summary>Creates a read-only stream of <see cref="SeekableContentText" />, which a transport can rewind.</summary>
    public static MemoryStream SeekableContent() => new("image-bytes"u8.ToArray(), writable: false);

    /// <summary>Creates a stream that fails every read with <see cref="ReadFailureMessage" />.</summary>
    public static ThrowingReadStream UnreadableContent() => new(new IOException(ReadFailureMessage));

    /// <summary>Creates the upload of a mountain photo whose length the caller leaves undeclared.</summary>
    public static CatalogTourImageUploadRequest OfUndeclaredLength(Stream content) =>
        new(Guid.CreateVersion7(), content, "mountain.jpg", "image/jpeg", "Cyclist on a mountain pass")
        {
            ContentLength = 0
        };

    /// <summary>Creates the upload of an image that cannot be read.</summary>
    public static CatalogTourImageUploadRequest Unreadable(Stream content) =>
        new(Guid.CreateVersion7(), content, "unreadable.jpg", "image/jpeg", "Unreadable image");

    /// <summary>Creates the upload of an image that cannot be read, whose length the caller leaves undeclared.</summary>
    public static CatalogTourImageUploadRequest UnreadableOfUndeclaredLength(Stream content) =>
        new(Guid.CreateVersion7(), content, "unreadable.jpg", "image/jpeg", "Unreadable image")
        {
            ContentLength = 0
        };
}
