using SharedKernel.Results;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.DomainRules;

/// <summary>Builds media images whose single deviation from a valid image is chosen by the test.</summary>
internal static class PublicMediaImageRuleTestData
{
    /// <summary>Identifier of the tour every created image is linked to unless links are supplied.</summary>
    public static readonly Guid TourId = Guid.Parse("018f3f4e-7b1a-7c3d-9e2f-4a5b6c7d8e9f");

    /// <summary>Creates an image from otherwise valid metadata with the given overrides.</summary>
    public static Result<PublicMediaImage> Create(
        string checksum = "sha256:abc",
        long fileSizeBytes = 2048,
        int width = 1200,
        MediaImageProcessingStatus status = MediaImageProcessingStatus.Ready,
        string altText = "Cyclists in the mountains",
        string? caption = null,
        bool isDecorative = false,
        IReadOnlyList<string>? tags = null,
        IReadOnlyList<MediaImageTourLink>? tourLinks = null)
    {
        return PublicMediaImage.Create(
            new PublicMediaImageMetadata
            {
                Id = Guid.CreateVersion7(),
                SourceObjectKey = "media/source.jpg",
                Checksum = checksum,
                ContentType = "image/jpeg",
                FileSizeBytes = fileSizeBytes,
                Dimensions = new MediaImageDimensions(width, 800),
                ProcessingStatus = status,
                AltText = altText,
                Caption = caption,
                IsDecorative = isDecorative
            },
            [new MediaImageResponsiveVariant("media/one-640.jpg", 640, 427, "image/jpeg", 1024)],
            tags ?? ["catalog"],
            tourLinks ?? [new MediaImageTourLink(TourId)]);
    }

    /// <summary>Creates a valid image linked to the shared tour.</summary>
    public static PublicMediaImage CreateLinked() =>
        Create().Value;

    /// <summary>Creates a valid decorative image with empty alternative text, linked to the shared tour.</summary>
    public static PublicMediaImage CreateDecorative() =>
        Create(altText: string.Empty, isDecorative: true).Value;
}
