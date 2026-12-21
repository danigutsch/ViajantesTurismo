using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Builds regenerated revisions that carry changes awaiting acknowledgement.</summary>
internal static class RegeneratedRevisionTestData
{
    /// <summary>Regenerates the only revision of the document with a changed source and template.</summary>
    public static DocumentRevision WithChanges(TravelDocument document, DocumentAuditContext context, DateTimeOffset createdAt)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);
        var replaced = document.Lineage.Revisions.Single();
        return document.Regenerate(replaced.Id, TravelDocumentBuilder.Draft(document.Lineage.SourceId, "2", "source-version-2"),
            createdAt, context).Value;
    }

    /// <summary>Regenerates with changes, begins the review and drops the audit entries written so far.</summary>
    public static DocumentRevision UnderReviewWithChanges(TravelDocument document, DocumentAuditContext context, DateTimeOffset createdAt)
    {
        var revision = WithChanges(document, context, createdAt);
        var review = document.BeginReview(revision.Id, createdAt);
        if (review.IsFailure)
        {
            throw new InvalidOperationException("The review of the regenerated revision did not begin.");
        }

        document.Lineage.ClearPendingAuditEntries();
        return revision;
    }
}
