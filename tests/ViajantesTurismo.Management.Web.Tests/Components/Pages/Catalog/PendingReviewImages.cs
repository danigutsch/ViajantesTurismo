namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Named photos awaiting accessibility review.</summary>
internal static class PendingReviewImages
{
    /// <summary>A described photo awaiting review, with no renditions yet.</summary>
    public static CatalogMediaImageDto Described() => new()
    {
        Id = Guid.CreateVersion7(),
        AltText = "Cyclists crossing a mountain pass.",
        ResponsiveVariants = [],
        RequiresHumanReview = true
    };

    /// <summary>A described photo awaiting review, with a 640 pixel JPEG rendition.</summary>
    public static CatalogMediaImageDto DescribedWithRendition() => Described() with { ResponsiveVariants = [JpegRendition()] };

    /// <summary>A 640 pixel wide JPEG rendition.</summary>
    public static CatalogMediaImageVariantDto JpegRendition() => new()
    {
        Width = 640,
        Height = 427,
        ContentType = "image/jpeg",
        FileSizeBytes = 640
    };
}
