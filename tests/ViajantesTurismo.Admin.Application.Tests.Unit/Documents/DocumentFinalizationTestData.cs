using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Builds recorded finalizations and the lineages a restore replay applies them to.</summary>
internal static class DocumentFinalizationTestData
{
    /// <summary>Gets the instant the source of record finalized the revision.</summary>
    public static DateTimeOffset FinalizedAt { get; } = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    /// <summary>Gets the bytes the source of record sealed.</summary>
    public static byte[] Artifact => "sealed artifact"u8.ToArray();

    /// <summary>Returns the finalization of <paramref name="revisionId" /> recorded with the digest of <paramref name="content" />.</summary>
    public static DocumentFinalizationRecord Recorded(DocumentLineage lineage, Guid revisionId, byte[] content)
    {
        ArgumentNullException.ThrowIfNull(lineage);

        return new DocumentFinalizationRecord(revisionId, lineage.Id, DocumentArtifactBody.ComputeSha256(content), FinalizedAt);
    }

    /// <summary>Moves a revision through review and approval and finalizes it with <paramref name="content" />.</summary>
    public static void Finalize(DocumentLineage lineage, Guid revisionId, byte[] content)
    {
        ArgumentNullException.ThrowIfNull(lineage);

        var now = FinalizedAt.UtcDateTime.AddDays(-1);
        var context = DocumentAuditTestData.CreateContext();
        lineage.BeginReview(revisionId, now, context).IsSuccess.ShouldBeTrue();
        lineage.Approve(revisionId, now, context).IsSuccess.ShouldBeTrue();
        lineage.Finalize(revisionId, content, now, context, TestRenderer.Version).IsSuccess.ShouldBeTrue();
        lineage.ClearDomainEvents();
    }

    /// <summary>Adds the next draft revision to the lineage, replacing <paramref name="replacesRevisionId" />, and returns it.</summary>
    public static DocumentDraft AddRevision(DocumentLineage lineage, Guid replacesRevisionId)
    {
        ArgumentNullException.ThrowIfNull(lineage);

        var created = lineage.CreateRevision(
            replacesRevisionId,
            DocumentLineageTestData.CreateContent(),
            FinalizedAt.UtcDateTime.AddDays(-1),
            DocumentAuditTestData.CreateContext());
        created.IsSuccess.ShouldBeTrue();
        lineage.ClearDomainEvents();
        return created.Value;
    }
}
