using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Creates the next revision of a draft from individual content values.</summary>
internal static class DocumentRevisionBuilder
{
    private const string DefaultFont = "system-ui, sans-serif";

    /// <summary>Creates the next revision of a draft with default branding colors and fonts.</summary>
    internal static Result<DocumentDraft> Revise(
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
