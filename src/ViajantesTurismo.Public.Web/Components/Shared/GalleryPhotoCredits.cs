using SharedKernel.AspNetCore.Seo;
using SharedKernel.Blazor.Site;
using SharedKernel.BuildingBlocks;
using SharedKernel.ContentRights;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Public.Web.Components.Shared;

/// <summary>
/// Presents the published Catalog photo credits of a gallery page: the per-photo credit and the Schema.org image metadata both
/// come from the same approved fields, and a credit that does not validate is left out of both.
/// </summary>
/// <param name="culture">The page culture.</param>
internal sealed class GalleryPhotoCredits(PublicPageCulture culture)
{
    /// <summary>Gets the localized labels of the credit fields and controls.</summary>
    public PhotoCreditLabels Labels => culture.IsPortuguese
        ? new PhotoCreditLabels("Autor", "Titular dos direitos", "Licenciante", "Créditos", "Fonte", "Licença",
            "Detalhes do crédito", "Alterações", "Alterações anteriores")
        : new PhotoCreditLabels("Creator", "Copyright owner", "Licensor", "Credited", "Source", "License",
            "Credit details", "Changes", "Earlier changes");

    /// <summary>Gets the credit shown with a photo, or <see langword="null" /> when the photo has no valid published credit.</summary>
    /// <param name="image">The gallery photo.</param>
    public PhotoCreditItem? Item(CatalogTourImageDto image)
    {
        ArgumentNullException.ThrowIfNull(image);

        if (image.Credit is not { } dto || PublicCredit(dto) is not { } credit)
        {
            return null;
        }

        return new PhotoCreditItem($"photo-credit-{image.Id:N}", PhotoLabel(image), credit)
        {
            TermsLabel = TermsLabel(credit.License),
        };
    }

    /// <summary>Gets the Schema.org image metadata of each credited photo, addressed by its served public rendition.</summary>
    /// <param name="images">The photos of the current page.</param>
    /// <param name="linkGenerator">The route link generator.</param>
    /// <param name="links">The canonical site links.</param>
    public IEnumerable<string> ImageMetadata(IEnumerable<CatalogTourImageDto> images, LinkGenerator linkGenerator, PublicSiteLinks links)
    {
        ArgumentNullException.ThrowIfNull(images);
        ArgumentNullException.ThrowIfNull(links);

        foreach (var image in images)
        {
            if (Item(image) is not { } item || TourImageRenditions.Fallback(image) is not { } rendition)
            {
                continue;
            }

            var contentUrl = WebUrl.Restore(links.Absolute(TourImageRenditions.Path(linkGenerator, image.Id, rendition)).AbsoluteUri);
            if (PhotoLicenseJsonLd.Serialize(contentUrl, item.Credit) is { } json)
            {
                yield return json;
            }
        }
    }

    private static PublicContentCredit? PublicCredit(CatalogPhotoCreditDto dto)
    {
        var license = ContentLicense.Create(Kind(dto.License), termsUrl: dto.LicenseTermsUrl?.OriginalString);
        if (license.IsFailure)
        {
            return null;
        }

        var attribution = ContentAttribution.Create(new ContentAttributionDefinition
        {
            Title = dto.WorkTitle,
            Parties = [new ContentCreditParty(dto.CreatorName, ContentCreditRole.Creator, Kind(dto.CreatorKind))],
            OriginalSourceUrl = dto.SourceUrl?.OriginalString,
            License = license.Value,
        });
        return attribution.IsSuccess ? attribution.Value.ToPublicCredit() : null;
    }

    private string PhotoLabel(CatalogTourImageDto image)
    {
        if (!string.IsNullOrWhiteSpace(image.Caption))
        {
            return image.Caption;
        }

        return string.IsNullOrWhiteSpace(image.AltText) ? culture.IsPortuguese ? "Foto" : "Photo" : image.AltText;
    }

    private string? TermsLabel(ContentLicense license)
    {
        var version = license.Version is { } recognized ? " " + recognized : string.Empty;
        return license.Kind switch
        {
            ContentLicenseKind.CcBy => "CC BY" + version,
            ContentLicenseKind.CcBySa => "CC BY-SA" + version,
            ContentLicenseKind.CcByNd => "CC BY-ND" + version,
            ContentLicenseKind.CcByNc => "CC BY-NC" + version,
            ContentLicenseKind.CcByNcSa => "CC BY-NC-SA" + version,
            ContentLicenseKind.CcByNcNd => "CC BY-NC-ND" + version,
            ContentLicenseKind.Cc0 => "CC0" + version,
            ContentLicenseKind.PublicDomainMark => culture.IsPortuguese ? "Marca de Domínio Público" : "Public Domain Mark",
            ContentLicenseKind.ReservedRights => culture.IsPortuguese ? "Todos os direitos reservados" : "All rights reserved",
            ContentLicenseKind.CustomTerms => culture.IsPortuguese ? "Termos do titular" : "Rights holder's terms",
            ContentLicenseKind.Permission => culture.IsPortuguese ? "Usado com permissão" : "Used with permission",
            _ => null,
        };
    }

    private static ContentCreditEntityKind Kind(CatalogPhotoCreditCreatorKind kind) => kind switch
    {
        CatalogPhotoCreditCreatorKind.Person => ContentCreditEntityKind.Person,
        CatalogPhotoCreditCreatorKind.Organization => ContentCreditEntityKind.Organization,
        _ => ContentCreditEntityKind.Unknown,
    };

    private static ContentLicenseKind Kind(CatalogPhotoCreditLicense license) => license switch
    {
        CatalogPhotoCreditLicense.Copyright => ContentLicenseKind.ReservedRights,
        CatalogPhotoCreditLicense.CustomTerms => ContentLicenseKind.CustomTerms,
        CatalogPhotoCreditLicense.Permission => ContentLicenseKind.Permission,
        CatalogPhotoCreditLicense.CcBy => ContentLicenseKind.CcBy,
        CatalogPhotoCreditLicense.CcBySa => ContentLicenseKind.CcBySa,
        CatalogPhotoCreditLicense.CcByNd => ContentLicenseKind.CcByNd,
        CatalogPhotoCreditLicense.CcByNc => ContentLicenseKind.CcByNc,
        CatalogPhotoCreditLicense.CcByNcSa => ContentLicenseKind.CcByNcSa,
        CatalogPhotoCreditLicense.CcByNcNd => ContentLicenseKind.CcByNcNd,
        CatalogPhotoCreditLicense.Cc0 => ContentLicenseKind.Cc0,
        CatalogPhotoCreditLicense.PublicDomainMark => ContentLicenseKind.PublicDomainMark,
        _ => ContentLicenseKind.Unknown,
    };
}
