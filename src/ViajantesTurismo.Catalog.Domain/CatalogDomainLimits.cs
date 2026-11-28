namespace ViajantesTurismo.Catalog.Domain;

/// <summary>
/// Defines domain-owned validation limits for Catalog aggregates and value objects.
/// </summary>
public static class CatalogDomainLimits
{
    /// <summary>
    /// The maximum length for default string fields such as identifiers.
    /// </summary>
    public const int MaxDefaultLength = 64;

    /// <summary>
    /// The maximum length for names and titles.
    /// </summary>
    public const int MaxNameLength = 128;

    /// <summary>
    /// The maximum length for public URL slugs.
    /// </summary>
    public const int MaxSlugLength = 128;

    /// <summary>The maximum number of photos in one Catalog tour album.</summary>
    public const int MaxGalleryPhotos = 500;

    /// <summary>
    /// The maximum length for image alternative text.
    /// </summary>
    public const int MaxAltTextLength = 256;

    /// <summary>
    /// The maximum length for image captions.
    /// </summary>
    public const int MaxCaptionLength = 256;

    /// <summary>
    /// The maximum length for media checksums.
    /// </summary>
    public const int MaxChecksumLength = 128;

    /// <summary>
    /// The maximum length for media content types.
    /// </summary>
    public const int MaxContentTypeLength = 128;

    /// <summary>
    /// The maximum length for media object keys.
    /// </summary>
    public const int MaxMediaObjectKeyLength = 1024;

    /// <summary>
    /// The maximum length for media attribution text.
    /// </summary>
    public const int MaxAttributionLength = 256;

    /// <summary>
    /// The maximum length for media copyright notices.
    /// </summary>
    public const int MaxCopyrightLength = 256;

    /// <summary>
    /// The maximum length for a reviewed photo credit name or original work title.
    /// </summary>
    public const int MaxPhotoCreditTextLength = 256;

    /// <summary>
    /// The maximum length for a reviewed photo credit source or terms address.
    /// </summary>
    public const int MaxPhotoCreditUrlLength = 2048;

    /// <summary>
    /// The maximum length for the opaque actor identifier on a photo credit audit record.
    /// </summary>
    public const int MaxPhotoCreditActorIdLength = 256;

    /// <summary>
    /// The maximum length for public content body text.
    /// </summary>
    public const int MaxBodyLength = 4000;

    /// <summary>
    /// The maximum length for CSS color values supported by public theme settings.
    /// </summary>
    public const int MaxCssColorLength = 7;

    /// <summary>
    /// The maximum length for CSS font family values supported by public theme settings.
    /// </summary>
    public const int MaxCssFontFamilyLength = 64;
}
