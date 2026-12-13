using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Names the source and template that a document revision would be generated from now.</summary>
internal static class CurrentDocumentOrigin
{
    /// <summary>Returns the current origin, or a conflict when no approved version of the template exists any more.</summary>
    /// <param name="revision">The revision whose source and template are checked.</param>
    /// <param name="sourceVersion">The version of the source data as it is now.</param>
    /// <param name="templates">The template registry.</param>
    public static Result<DocumentOrigin> Of(DocumentRevision revision, string sourceVersion, DocumentTemplateRegistry templates)
    {
        var template = templates.SelectCurrent(revision.Origin.TemplateId);
        if (template.IsFailure)
        {
            return DocumentErrors.TemplateChangedSinceDraft().ConvertError<DocumentOrigin>();
        }

        return Result.Ok(revision.Origin with
        {
            SourceVersion = sourceVersion,
            TemplateVersion = template.Value.Version
        });
    }
}
