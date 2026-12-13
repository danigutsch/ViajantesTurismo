using System.Globalization;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

/// <summary>Builds valid <c>PublicMediaImage</c> instances for tests.</summary>
internal static class PublicMediaImageTestFactory
{
    /// <summary>Creates a ready image linked to the tour, generating the image identifier when omitted.</summary>
    public static PublicMediaImage CreateImage(
        Guid tourId,
        int displayOrder,
        bool isCover,
        Guid? imageId = null,
        string altText = "Cyclists in the mountains")
    {
        return CreateImage(tourId, imageId ?? Guid.CreateVersion7(), displayOrder, isCover, altText);
    }

    /// <summary>Creates a ready image with one responsive variant linked to the tour.</summary>
    public static PublicMediaImage CreateImage(
        Guid tourId,
        Guid imageId,
        int displayOrder,
        bool isCover,
        string altText = "Cyclists in the mountains")
    {
        var result = PublicMediaImage.Create(
            new PublicMediaImageMetadata
            {
                Id = imageId,
                SourceObjectKey = "media/source.jpg",
                Checksum = "sha256:abc",
                ContentType = "image/jpeg",
                FileSizeBytes = 2048,
                Dimensions = new MediaImageDimensions(1200, 800),
                ProcessingStatus = MediaImageProcessingStatus.Ready,
                AltText = altText
            },
            [new MediaImageResponsiveVariant("media/one-640.jpg", 640, 427, "image/jpeg", 1024)],
            ["mountain"],
            [new MediaImageTourLink(tourId, displayOrder, isCover)]);

        return result.Value;
    }

    /// <summary>Creates a ready image with two renditions, a caption and the given gallery placements.</summary>
    public static PublicMediaImage CreateGalleryImage(IReadOnlyList<MediaImageTourLink> tourLinks) =>
        PublicMediaImage.Create(
            new PublicMediaImageMetadata
            {
                Id = Guid.CreateVersion7(),
                SourceObjectKey = "media/source.jpg",
                Checksum = "sha256:abc",
                ContentType = "image/jpeg",
                FileSizeBytes = 2048,
                Dimensions = new MediaImageDimensions(1200, 800),
                ProcessingStatus = MediaImageProcessingStatus.Ready,
                AltText = "Cyclists in the mountains",
                Caption = "Morning ride"
            },
            [
                new MediaImageResponsiveVariant("media/one-1280.jpg", 1280, 853, "image/jpeg", 4096),
                new MediaImageResponsiveVariant("media/one-640.jpg", 640, 427, "image/jpeg", 1024)
            ],
            ["mountain", "summer"],
            tourLinks).Value;

    /// <summary>Creates a pending image with no variants and a link to a new tour.</summary>
    public static PublicMediaImage CreatePendingImage(Guid imageId, long fileSizeBytes)
    {
        var result = PublicMediaImage.Create(
            new PublicMediaImageMetadata
            {
                Id = imageId,
                SourceObjectKey = "media/original.png",
                Checksum = "sha256:abc",
                ContentType = "image/png",
                FileSizeBytes = fileSizeBytes,
                Dimensions = new MediaImageDimensions(1, 1),
                ProcessingStatus = MediaImageProcessingStatus.Pending,
                AltText = "Test image"
            },
            [],
            ["test"],
            [new MediaImageTourLink(Guid.CreateVersion7(), 0, true)]);

        return result.Value;
    }

    /// <summary>Creates a ready image whose variant URI embeds the processing version.</summary>
    public static PublicMediaImage CreateReadyImageForProcessingVersion(Guid imageId, int processingVersion)
    {
        return CreateReadyImageWithVariantUri(
            imageId,
            new Uri(string.Create(
                CultureInfo.InvariantCulture,
                $"https://cdn.example/media/{imageId:N}/v{processingVersion}/640-jpeg.jpg")));
    }

    /// <summary>Creates a ready image whose single variant object key is the URI path.</summary>
    public static PublicMediaImage CreateReadyImageWithVariantUri(Guid imageId, Uri variantUri)
    {
        return CreateImageWithVariants(
            Guid.CreateVersion7(),
            imageId,
            MediaImageProcessingStatus.Ready,
            [new MediaImageResponsiveVariant(variantUri.AbsolutePath.TrimStart('/'), 640, 427, "image/jpeg", 1024)]);
    }

    /// <summary>Creates an image with the given status and variants, linked as cover to the tour.</summary>
    public static PublicMediaImage CreateImageWithVariants(
        Guid tourId,
        Guid imageId,
        MediaImageProcessingStatus processingStatus,
        IReadOnlyList<MediaImageResponsiveVariant> variants)
    {
        var result = PublicMediaImage.Create(
            new PublicMediaImageMetadata
            {
                Id = imageId,
                SourceObjectKey = "media/source.jpg",
                Checksum = "sha256:abc",
                ContentType = "image/jpeg",
                FileSizeBytes = 2048,
                Dimensions = new MediaImageDimensions(1200, 800),
                ProcessingStatus = processingStatus,
                AltText = "Cyclists in the mountains"
            },
            variants,
            ["mountain"],
            [new MediaImageTourLink(tourId, 0, true)]);

        return result.Value;
    }
}
