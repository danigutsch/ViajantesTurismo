namespace ViajantesTurismo.Public.Web.Tests.Infrastructure;

/// <summary>Creates public tour fixtures for component and host tests.</summary>
internal static class PublicTourTestData
{
    /// <summary>Builds a catalog image with a single 640x427 JPEG variant.</summary>
    public static CatalogTourImageDto CreateImage(string altText, string? caption = null)
    {
        return new CatalogTourImageDto
        {
            Id = Guid.CreateVersion7(),
            AltText = altText,
            Caption = caption,
            ResponsiveVariants =
            [
                new CatalogMediaImageVariantDto { Width = 640, Height = 427, ContentType = "image/jpeg", FileSizeBytes = 1024 }
            ]
        };
    }

    /// <summary>Builds a tour summary, with one sample image when <paramref name="includeImage"/> is true.</summary>
    public static TourSummaryDto CreateSummary(string slug, string title, bool includeImage)
    {
        return new TourSummaryDto
        {
            Title = title,
            Slug = slug,
            Summary = $"Discover {title} by bicycle.",
            Images = includeImage
                ?
                [
                    new CatalogTourImageDto
                    {
                        Id = Guid.Parse("55555555-5555-5555-5555-555555555555"),
                        AltText = "Cyclists on the Camino",
                        Caption = "Camino caption",
                        ResponsiveVariants =
                        [
                            new CatalogMediaImageVariantDto { Width = 640, Height = 427, ContentType = "image/jpeg", FileSizeBytes = 1024 }
                        ]
                    }
                ]
                : [],
            UpdatedAt = TimeProvider.System.GetUtcNow()
        };
    }

    /// <summary>Builds tour details with generated summary, description and itinerary and no images.</summary>
    public static TourDetailsDto CreateDetails(string slug, string title)
    {
        return new TourDetailsDto
        {
            Title = title,
            Slug = slug,
            Summary = $"Discover {title} by bicycle.",
            Description = $"A detailed description of {title}.",
            Itinerary = $"Day one: explore {title}.",
            Images = [],
            UpdatedAt = TimeProvider.System.GetUtcNow()
        };
    }
}
