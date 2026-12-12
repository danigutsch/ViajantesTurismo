namespace ViajantesTurismo.Public.Web.Tests.Components.Shared;

/// <summary>Builds gallery photos and their published credits.</summary>
internal static class GalleryPhotoCreditsTestData
{
    /// <summary>Creates a published credit with the given license and no terms address.</summary>
    public static CatalogPhotoCreditDto Credit(CatalogPhotoCreditLicense license) => new()
    {
        CreatorName = "Ana Silva",
        CreatorKind = CatalogPhotoCreditCreatorKind.Person,
        WorkTitle = "Por do sol na Serra",
        SourceUrl = new Uri("https://archive.example.org/photos/serra"),
        License = license,
    };

    /// <summary>Creates a captioned gallery photo with one JPEG rendition and the given credit.</summary>
    public static CatalogTourImageDto Photo(CatalogPhotoCreditDto? credit) => new()
    {
        Id = Guid.CreateVersion7(),
        AltText = "Riders on the ridge",
        Caption = "Sunset over the ridge",
        Credit = credit,
        ResponsiveVariants = [new CatalogMediaImageVariantDto { Width = 640, Height = 427, ContentType = "image/jpeg", FileSizeBytes = 1024 }],
    };
}
