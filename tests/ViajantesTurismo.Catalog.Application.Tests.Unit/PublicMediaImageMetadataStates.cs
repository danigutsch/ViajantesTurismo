using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

/// <summary>Named starting states for the metadata that creates a public media image.</summary>
internal static class PublicMediaImageMetadataStates
{
    /// <summary>Metadata of a processed image whose source object key is <c>media/source.jpg</c>.</summary>
    public static PublicMediaImageMetadata Ready() => Create(MediaImageProcessingStatus.Ready, "media/source.jpg");

    /// <summary>Metadata of an image that still waits for processing, stored under the source object key.</summary>
    /// <param name="sourceObjectKey">The key the original is stored under.</param>
    public static PublicMediaImageMetadata Pending(string sourceObjectKey) => Create(MediaImageProcessingStatus.Pending, sourceObjectKey);

    private static PublicMediaImageMetadata Create(MediaImageProcessingStatus status, string sourceObjectKey) => new()
    {
        Id = Guid.CreateVersion7(),
        SourceObjectKey = sourceObjectKey,
        Checksum = "sha256:abc",
        ContentType = "image/jpeg",
        FileSizeBytes = 2048,
        Dimensions = new MediaImageDimensions(1200, 800),
        ProcessingStatus = status,
        AltText = "Cyclists in the mountains"
    };
}
