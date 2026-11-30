using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.UnitTests.Documents;

/// <summary>Builds synthetic disposition history exports for unit tests.</summary>
internal static class DocumentDispositionExportTestData
{
    /// <summary>Creates one synthetic entry of every disposition kind, all at the same instant.</summary>
    public static DocumentDispositionEntry[] OneOfEachKind(Guid lineageId, DateTimeOffset at)
    {
        var holdId = Guid.CreateVersion7();
        var requestId = Guid.CreateVersion7();
        var revisionId = Guid.CreateVersion7();
        return
        [
            DocumentDispositionEntry.HoldPlaced(DocumentDispositionTestData.Placement(holdId, lineageId, at)).Value,
            DocumentDispositionEntry.HoldReleaseProposed(DocumentDispositionTestData.Proposal(requestId, holdId, lineageId, at, 2)).Value,
            DocumentDispositionEntry.HoldReleaseWithdrawn(holdId, lineageId, requestId, "actor-0002", at).Value,
            DocumentDispositionEntry.HoldReleased(holdId, lineageId, "actor-0002", "reason.case-closed", at, requestId, 2).Value,
            DocumentDispositionEntry.HoldReleased(Guid.CreateVersion7(), lineageId, "actor-0001", "reason.case-closed", at).Value,
            DocumentDispositionEntry.DraftRevisionPurged(Guid.CreateVersion7(), lineageId, at).Value,
            DocumentDispositionEntry.DraftRevisionErased(Guid.CreateVersion7(), lineageId, at).Value,
            DocumentDispositionEntry.AuditRecordPurged(Guid.CreateVersion7(), null, at).Value,
            DocumentDispositionEntry.IdempotencyEntryPurged("documents:finalize", new string('b', 64), lineageId, at).Value,
            DocumentDispositionEntry.CustomerAnonymized(Guid.CreateVersion7(), at).Value,
            DocumentDispositionEntry.BookingStaffTextErased(Guid.CreateVersion7(), at).Value,
            DocumentDispositionEntry.RevisionFinalized(new DocumentFinalizationRecord(revisionId, lineageId, new string('c', 64), at)).Value,
            DocumentDispositionEntry.RevisionVoided(new DocumentVoidRecord(revisionId, lineageId, DocumentVoidReason.ApprovalWithdrawn, at)).Value,
            SubjectRequest(SubjectRequestAction.Opened, at),
            SubjectRequest(SubjectRequestAction.IdentityVerified, at),
            SubjectRequest(SubjectRequestAction.ExportDelivered, at),
            SubjectRequest(SubjectRequestAction.ErasureRequested, at),
            SubjectRequest(SubjectRequestAction.ErasureCompleted, at),
            SubjectRequest(SubjectRequestAction.ErasureRefused, at),
            SubjectRequest(SubjectRequestAction.Rejected, at),
        ];
    }

    /// <summary>Creates a valid export of a hold placement and an audit removal after the backup point.</summary>
    public static DocumentDispositionHistoryExport Export(DateTimeOffset backupPoint, DateTimeOffset exportedAt, Guid lineageId)
    {
        var watermark = DocumentDispositionTestData.Watermark(backupPoint.AddHours(1));
        var placed = DocumentDispositionEntry.HoldPlaced(
            DocumentDispositionTestData.Placement(Guid.CreateVersion7(), lineageId, backupPoint.AddMinutes(5))).Value;
        var purged = DocumentDispositionTestData.Removal(lineageId, backupPoint.AddMinutes(1));
        return DocumentDispositionHistoryExport.From(DocumentDispositionTestData.Snapshot(backupPoint, watermark, placed, purged), exportedAt).Value;
    }

    /// <summary>Restates the entry count and the content hash of a changed export, as a forged file would.</summary>
    public static DocumentDispositionHistoryExport Rehash(DocumentDispositionHistoryExport export) =>
        export with
        {
            EntryCount = export.Entries.Count,
            ContentSha256 = export.ComputeContentSha256()
        };

    private static DocumentDispositionEntry SubjectRequest(SubjectRequestAction action, DateTimeOffset at) =>
        DocumentDispositionEntry.SubjectRequestChanged(
            new SubjectRequestRecordedChange(Guid.CreateVersion7(), Guid.CreateVersion7(), SubjectRequestKind.Erasure, action, "actor-0001", at)
            {
                ActiveStaffCount = action is SubjectRequestAction.ErasureRequested or SubjectRequestAction.ErasureCompleted or SubjectRequestAction.ErasureRefused ? 2 : null,
                VerificationMethod = action == SubjectRequestAction.IdentityVerified ? IdentityVerificationMethod.KnownContactChannel : null,
                RefusalReason = action == SubjectRequestAction.ErasureRefused ? SubjectRequestRefusalReason.DispositionHold : null,
                RejectionReasonCode = action == SubjectRequestAction.Rejected ? "reason.identity-unverified" : null,
            }).Value;
}
