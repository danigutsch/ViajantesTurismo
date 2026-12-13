using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Testing.Builders;

/// <summary>Moves travel documents through their lifecycle with the source and template they were generated from.</summary>
public static class TravelDocumentSteps
{
    /// <summary>Returns a revision that the document holds.</summary>
    /// <param name="document">The document.</param>
    /// <param name="revisionId">The revision.</param>
    public static DocumentRevision Revision(this TravelDocument document, Guid revisionId)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.Lineage.GetRevision(revisionId) ?? throw new InvalidOperationException("The document holds no such revision.");
    }

    /// <summary>Returns the newest revision.</summary>
    /// <param name="document">The document.</param>
    public static DocumentRevision Latest(this TravelDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.Lineage.Revisions[^1];
    }

    /// <summary>Starts the review of a revision.</summary>
    /// <param name="document">The document.</param>
    /// <param name="revisionId">The revision.</param>
    /// <param name="at">When the review starts.</param>
    public static Result BeginReview(this TravelDocument document, Guid revisionId, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.Lineage.BeginReview(revisionId, TravelDocumentBuilder.AuditContext().At(at));
    }

    /// <summary>Approves a revision whose source and template did not change.</summary>
    /// <param name="document">The document.</param>
    /// <param name="revisionId">The revision.</param>
    /// <param name="at">When the revision is approved.</param>
    public static Result Approve(this TravelDocument document, Guid revisionId, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.Approve(revisionId, document.Revision(revisionId).Origin, at, TravelDocumentBuilder.AuditContext());
    }

    /// <summary>Finalizes a revision whose source and template did not change.</summary>
    /// <param name="document">The document.</param>
    /// <param name="revisionId">The revision.</param>
    /// <param name="content">The artifact bytes.</param>
    /// <param name="at">When the revision is finalized.</param>
    public static Result Finalize(this TravelDocument document, Guid revisionId, byte[] content, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.Finalize(
            revisionId,
            new RenderedDocumentArtifact(content, TestRenderer.Version),
            document.Revision(revisionId).Origin,
            at,
            TravelDocumentBuilder.AuditContext());
    }

    /// <summary>Reviews and approves a revision, and fails when a step is refused.</summary>
    /// <param name="document">The document.</param>
    /// <param name="revisionId">The revision.</param>
    /// <param name="at">When both steps happen.</param>
    public static TravelDocument Approved(this TravelDocument document, Guid revisionId, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(document);
        Require(document.BeginReview(revisionId, at));
        if (document.GetFacts(revisionId)!.RequiresManualReview)
        {
            Require(document.AcknowledgeChanges(revisionId, TravelDocumentBuilder.AuditContext()));
        }

        Require(document.Approve(revisionId, at));
        return document;
    }

    /// <summary>Reviews, approves and finalizes a revision, and fails when a step is refused.</summary>
    /// <param name="document">The document.</param>
    /// <param name="revisionId">The revision.</param>
    /// <param name="content">The artifact bytes.</param>
    /// <param name="at">When every step happens.</param>
    public static TravelDocument Finalized(this TravelDocument document, Guid revisionId, byte[] content, DateTimeOffset at)
    {
        Require(document.Approved(revisionId, at).Finalize(revisionId, content, at));
        document.ClearDomainEvents();
        document.Lineage.ClearPendingAuditEntries();
        return document;
    }

    /// <summary>Adds a revision generated from the same booking, and fails when it is refused.</summary>
    /// <param name="document">The document.</param>
    /// <param name="replacesRevisionId">The revision to replace.</param>
    /// <param name="at">When the revision is generated.</param>
    /// <param name="draft">The draft, or one with the same source and template.</param>
    /// <returns>The new revision.</returns>
    public static DocumentRevision Regenerated(
        this TravelDocument document, Guid replacesRevisionId, DateTimeOffset at, TravelDocumentDraft? draft = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        var regenerated = document.Regenerate(
            replacesRevisionId, draft ?? TravelDocumentBuilder.Draft(document.Lineage.SourceId), at, TravelDocumentBuilder.AuditContext()).Value;
        document.Lineage.ClearPendingAuditEntries();
        return regenerated;
    }

    private static void Require(Result step)
    {
        if (step.TryGetError(out var error))
        {
            throw new InvalidOperationException($"The test document refused a lifecycle step: {error.Detail}");
        }
    }
}
