using SharedKernel.DocumentRendering;
using SharedKernel.DocumentWorkflow;
using SharedKernel.InputNormalization;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>Carries generated content with the facts a travel document records about it.</summary>
/// <param name="Origin">The booking or tour, its version, and the template the content was generated from.</param>
/// <param name="Content">The generated content with its captured branding.</param>
public sealed record TravelDocumentDraft(DocumentOrigin Origin, DocumentContent Content)
{
    /// <summary>Gets the revision of the Branding event that supplied the captured branding.</summary>
    public required long BrandingSourceRevision
    {
        get; init;
    }

    /// <summary>Gets the customers who travel on the booking, or an empty list for a tour document.</summary>
    public required IReadOnlyList<Guid> TravelerCustomerIds
    {
        get; init;
    }

    /// <summary>Checks the travelers and the captured branding that a document of the type must carry.</summary>
    internal Result CheckFor(DocumentType type)
    {
        var travelers = CheckTravelers(type.BelongsToTour(), TravelerCustomerIds);
        if (travelers.IsFailure)
        {
            return travelers;
        }

        if (BrandingSourceRevision <= 0)
        {
            return DocumentErrors.InvalidValue("brandingSourceRevision");
        }

        return Content.Branding is { } branding ? CheckBranding(branding) : DocumentErrors.ValueRequired("branding");
    }

    private static Result CheckTravelers(bool belongsToTour, IReadOnlyList<Guid> travelerCustomerIds)
    {
        const string field = "travelerCustomerIds";
        if (travelerCustomerIds is null)
        {
            return DocumentErrors.ValueRequired(field);
        }

        if (belongsToTour)
        {
            return travelerCustomerIds.Count == 0 ? Result.Ok() : DocumentErrors.InvalidValue(field);
        }

        if (travelerCustomerIds.Count == 0)
        {
            return DocumentErrors.ValueRequired(field);
        }

        return travelerCustomerIds.Count <= DocumentLimits.MaxTravelersPerBooking
            && !travelerCustomerIds.Contains(Guid.Empty)
            && travelerCustomerIds.Distinct().Count() == travelerCustomerIds.Count
            ? Result.Ok()
            : DocumentErrors.InvalidValue(field);
    }

    private static Result CheckBranding(DocumentBrandingSnapshot branding)
    {
        foreach (var (field, value, maxLength) in new[]
        {
            ("brandingVersion", branding.Version, DocumentLimits.MaxBrandingVersionLength),
            ("brandingName", branding.BrandName, DocumentLimits.MaxBrandingNameLength),
            ("brandingPrimaryColor", branding.PrimaryColor, DocumentLimits.MaxBrandingTokenLength),
            ("brandingAccentColor", branding.AccentColor, DocumentLimits.MaxBrandingTokenLength),
            ("brandingBackgroundColor", branding.BackgroundColor, DocumentLimits.MaxBrandingTokenLength),
            ("brandingTextColor", branding.TextColor, DocumentLimits.MaxBrandingTokenLength),
            ("brandingHeadingFontFamily", branding.HeadingFontFamily, DocumentLimits.MaxBrandingTokenLength),
            ("brandingBodyFontFamily", branding.BodyFontFamily, DocumentLimits.MaxBrandingTokenLength),
            ("brandingFooterText", branding.FooterText, DocumentLimits.MaxBrandingTokenLength),
        })
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return DocumentErrors.ValueRequired(field);
            }

            if (value.Length > maxLength)
            {
                return DocumentErrors.ValueTooLong(field, maxLength);
            }
        }

        return CheckLogo(branding.LogoUri);
    }

    private static Result CheckLogo(Uri? logoUri)
    {
        const string field = "brandingLogoUri";
        if (logoUri?.OriginalString.Length > DocumentLimits.MaxBrandingLogoUriLength)
        {
            return DocumentErrors.ValueTooLong(field, DocumentLimits.MaxBrandingLogoUriLength);
        }

        return logoUri is not null &&
            WebAssetUriSanitizer.NormalizeRasterDataImage(logoUri.OriginalString, DocumentLimits.MaxBrandingLogoUriLength) is null
                ? DocumentErrors.InvalidValue(field)
                : Result.Ok();
    }
}
