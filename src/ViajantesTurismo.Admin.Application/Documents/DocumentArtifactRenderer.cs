using SharedKernel.DocumentRendering;
using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Renders the reviewed content of a document as deterministic HTML.</summary>
internal static class DocumentArtifactRenderer
{
    /// <summary>Renders the content exactly as it was reviewed, or returns a validation error when the artifact exceeds its limit.</summary>
    public static Result<RenderedDocumentArtifact> Render(DocumentContent content, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(content);

        try
        {
            var html = HtmlDocumentRenderer.Render(content.ToRenderRequest(), DocumentLimits.MaxFinalizedArtifactBytes, ct);
            return Result.Ok(new RenderedDocumentArtifact(html, DocumentArtifactRendererVersion.Current));
        }
        catch (InvalidDataException)
        {
            return DocumentErrors.ArtifactContentTooLarge().ConvertError<RenderedDocumentArtifact>();
        }
    }
}
