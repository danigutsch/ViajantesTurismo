using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Builds synthetic disposition history entries and watermarks for unit tests.</summary>
internal static class DocumentDispositionTestData
{
    /// <summary>Creates a synthetic hold placement with opaque codes and a 90-day review date.</summary>
    public static DocumentHoldPlacement Placement(Guid holdId, Guid lineageId, DateTimeOffset placedAt) => new(
        holdId, lineageId, "LegalClaim", "purpose.claim-001", "authority:case-0001", "actor-0001", placedAt, placedAt, placedAt.AddDays(90), null);

    /// <summary>Creates the recorded proposal of a release request for a hold, made while <paramref name="activeStaffCount" /> members were active.</summary>
    public static DocumentHoldReleaseProposal Proposal(Guid requestId, Guid holdId, Guid lineageId, DateTimeOffset proposedAt, int activeStaffCount) =>
        new(requestId, holdId, lineageId, "actor-0001", "reason.case-closed", proposedAt, activeStaffCount);

    /// <summary>Creates a snapshot that starts exactly where a replay for the backup point needs it to.</summary>
    public static DocumentDispositionHistorySnapshot Snapshot(
        DateTimeOffset backupPoint, DocumentDispositionWatermark watermark, params DocumentDispositionEntry[] entries) =>
        new(DocumentDispositionHistorySnapshot.StartFor(backupPoint), entries, watermark);

    /// <summary>Describes a restore that holds the given entries and no watermark.</summary>
    public static DocumentRestoredHistory Restored(DateTimeOffset? newestEntryAt = null, params Guid[] present) =>
        new(present.ToHashSet(), newestEntryAt, 0, null);

    /// <summary>Creates an audit removal entry at the given time.</summary>
    public static DocumentDispositionEntry Removal(Guid lineageId, DateTimeOffset at) =>
        DocumentDispositionEntry.AuditRecordPurged(Guid.CreateVersion7(), lineageId, at).Value;

    /// <summary>Creates a watermark recorded exactly one settling period after its completeness point.</summary>
    public static DocumentDispositionWatermark Watermark(DateTimeOffset completeThrough) =>
        DocumentDispositionWatermark.Advance(
            completeThrough, null, "system:history-export", completeThrough + DocumentDispositionLimits.WatermarkSettlingPeriod).Value;
}
