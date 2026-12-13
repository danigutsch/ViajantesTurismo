using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Assembles generated fields, the template's fixed text and the captured branding into a document draft.</summary>
internal static class TravelDocumentDraftFactory
{
    /// <summary>Creates the draft, or the failure of the template to accept the fields.</summary>
    /// <param name="template">The current approved template version.</param>
    /// <param name="fields">The generated fields.</param>
    /// <param name="sourceId">The booking or tour the fields were read from.</param>
    /// <param name="sourceVersion">The version of the data the fields were read from.</param>
    /// <param name="branding">The captured branding.</param>
    /// <param name="travelerCustomerIds">The customers of the source booking, or none for a tour document.</param>
    public static Result<TravelDocumentDraft> Create(
        DocumentTemplate template,
        IReadOnlyList<DocumentContentField> fields,
        Guid sourceId,
        string sourceVersion,
        CapturedBranding branding,
        IReadOnlyList<Guid> travelerCustomerIds)
    {
        var content = template.CreateContent(fields, branding.Snapshot);
        return content.IsFailure
            ? content.ConvertError<DocumentContent, TravelDocumentDraft>()
            : Result.Ok(new TravelDocumentDraft(new DocumentOrigin(sourceId, sourceVersion, template.Id, template.Version), content.Value)
            {
                BrandingSourceRevision = branding.SourceRevision,
                TravelerCustomerIds = travelerCustomerIds
            });
    }
}
