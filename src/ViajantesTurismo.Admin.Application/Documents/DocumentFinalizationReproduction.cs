using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>
/// Renders the artifact of a restored, unfinalized revision exactly as finalization renders it, so a restore replay can
/// compare its digest with the one the source of record sealed.
/// </summary>
public static class DocumentFinalizationReproduction
{
    /// <summary>Gets the build identities of the renderer, to record on an artifact the replay seals again.</summary>
    public static string RendererVersion => DocumentArtifactRendererVersion.Current;

    /// <summary>Renders the artifact of a revision from its registered template version.</summary>
    /// <param name="revision">The restored revision.</param>
    /// <param name="templates">The template registry.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>
    /// The rendered bytes, or <see langword="null" /> when the recorded content cannot be reproduced: the template version is
    /// no longer registered, or the revision is a payment instruction, whose artifact is sealed encrypted and differs on
    /// every encryption.
    /// </returns>
    public static byte[]? Render(DocumentDraft revision, DocumentTemplateRegistry templates, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(revision);
        ArgumentNullException.ThrowIfNull(templates);

        if (revision.RequiresPaymentInstructionWorkflow)
        {
            return null;
        }

        var rendered = DocumentArtifactRenderer.Render(revision, templates, ct);
        return rendered.IsSuccess ? rendered.Value : null;
    }
}
