using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Testing.Builders;

/// <summary>Creates document revisions of a fresh lineage from individual content values.</summary>
public static class DocumentDraftBuilder
{
    private const string DefaultFont = "system-ui, sans-serif";

    /// <summary>Creates the first revision of a booking document with default branding colors and fonts.</summary>
    public static Result<DocumentDraft> Create(
        Guid bookingId,
        DocumentType type,
        DocumentAudience audience,
        string templateId,
        string templateVersion,
        string sourceVersion,
        IEnumerable<DocumentField> fields,
        string brandingVersion,
        string brandingName,
        Uri? brandingLogoUri,
        long brandingSourceRevision,
        DateTime createdAt) => Create(
            bookingId, type, audience, templateId, templateVersion, sourceVersion, fields, brandingVersion, brandingName, brandingLogoUri,
            "#000000", "#000000", "#ffffff", "#000000", DefaultFont, DefaultFont, brandingName, brandingSourceRevision, createdAt);

    /// <summary>Creates the first revision of a booking document.</summary>
    public static Result<DocumentDraft> Create(
        Guid bookingId,
        DocumentType type,
        DocumentAudience audience,
        string templateId,
        string templateVersion,
        string sourceVersion,
        IEnumerable<DocumentField> fields,
        string brandingVersion,
        string brandingName,
        Uri? brandingLogoUri,
        string brandingPrimaryColor,
        string brandingAccentColor,
        string brandingBackgroundColor,
        string brandingTextColor,
        string brandingHeadingFontFamily,
        string brandingBodyFontFamily,
        string brandingFooterText,
        long brandingSourceRevision,
        DateTime createdAt) => DocumentDraft.CreateForLineage(
            Guid.CreateVersion7(),
            bookingId,
            null,
            type,
            audience,
            new DocumentDraftContent(
                templateId, templateVersion, sourceVersion, [.. fields], brandingVersion, brandingName, brandingLogoUri,
                brandingPrimaryColor, brandingAccentColor, brandingBackgroundColor, brandingTextColor,
                brandingHeadingFontFamily, brandingBodyFontFamily, brandingFooterText)
            {
                BrandingSourceRevision = brandingSourceRevision,
                TravelerCustomerIds = [Guid.CreateVersion7()],
            },
            createdAt);

    /// <summary>Creates the next revision of a draft with default branding colors and fonts.</summary>
    public static Result<DocumentDraft> Revise(
        DocumentDraft draft,
        string templateId,
        string templateVersion,
        string sourceVersion,
        IEnumerable<DocumentField> fields,
        string brandingVersion,
        string brandingName,
        Uri? brandingLogoUri,
        long brandingSourceRevision,
        DateTime createdAt)
    {
        ArgumentNullException.ThrowIfNull(draft);
        return draft.CreateReplacement(
            new DocumentDraftContent(
                templateId, templateVersion, sourceVersion, [.. fields], brandingVersion, brandingName, brandingLogoUri,
                "#000000", "#000000", "#ffffff", "#000000", DefaultFont, DefaultFont, brandingName)
            {
                BrandingSourceRevision = brandingSourceRevision,
                TravelerCustomerIds = draft.TravelerCustomerIds,
            },
            draft.Revision + 1,
            createdAt);
    }
}
