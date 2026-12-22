using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Builds recorded finalizations and the documents a restore replay applies them to.</summary>
internal static class DocumentFinalizationTestData
{
    /// <summary>Gets the instant the source of record finalized the revision.</summary>
    public static DateTimeOffset FinalizedAt { get; } = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    /// <summary>Gets the bytes the source of record sealed.</summary>
    public static byte[] Artifact => "sealed artifact"u8.ToArray();

    /// <summary>Returns the finalization of <paramref name="revisionId" /> recorded with the digest of <paramref name="content" />.</summary>
    public static DocumentFinalizationRecord Recorded(TravelDocument document, Guid revisionId, byte[] content) =>
        new(revisionId, document.Id, DocumentArtifactDigest.ComputeSha256(content), FinalizedAt);

    /// <summary>Moves a revision through review and approval and finalizes it with <paramref name="content" /> before the recorded instant.</summary>
    public static void Finalize(TravelDocument document, Guid revisionId, byte[] content) =>
        document.Finalized(revisionId, content, FinalizedAt.AddDays(-1));

    /// <summary>Adds the next draft revision to the document, replacing <paramref name="replacesRevisionId" />, and returns it.</summary>
    public static DocumentRevision AddRevision(TravelDocument document, Guid replacesRevisionId) =>
        document.Regenerated(replacesRevisionId, FinalizedAt.AddDays(-1));

    /// <summary>Replays a finalization of <paramref name="revisionId" /> that the restored content cannot reproduce.</summary>
    public static void LoseFinalization(TravelDocument document, Guid revisionId)
    {
        var outcome = document.RestoreFinalization(
            Recorded(document, revisionId, Artifact), new RenderedDocumentArtifact("edited content"u8.ToArray(), TestRenderer.Version));
        if (outcome != DocumentReplayOutcome.RegenerationRequired)
        {
            throw new InvalidOperationException($"The finalization was not lost: {outcome}.");
        }
    }
}
