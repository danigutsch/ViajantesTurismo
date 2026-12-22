using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

/// <summary>Assertions on the evidence a draft or idempotency retention purge recorded.</summary>
internal static class DocumentRetentionPurgeShouldExtensions
{
    /// <summary>Asserts that the evidence records a purge of the kind with the outcome and the purged and held counts.</summary>
    public static void ShouldRecord(
        this DocumentRetentionPurgeRecord evidence,
        DocumentRetentionPurgeKind kind,
        DocumentRetentionPurgeOutcome outcome,
        int purgedCount,
        int heldCount)
    {
        evidence.Kind.ShouldBe(kind);
        evidence.Outcome.ShouldBe(outcome);
        evidence.PurgedCount.ShouldBe(purgedCount);
        evidence.HeldCount.ShouldBe(heldCount);
    }
}
