using SharedKernel.Integrity;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Builds synthetic disposition history exports for unit tests.</summary>
internal static class DocumentDispositionExportTestData
{
    /// <summary>Gets the synthetic key that signs test exports.</summary>
    public static HmacSigningKey Key { get; } = CreateKey("test-2026-11", 1);

    /// <summary>Gets a second synthetic key with another identifier and other material.</summary>
    public static HmacSigningKey OtherKey { get; } = CreateKey("test-2026-12", 2);

    /// <summary>Gets the ring that holds only <see cref="Key" />.</summary>
    public static HmacKeyRing KeyRing { get; } = Ring(Key);

    /// <summary>Creates a synthetic key whose 32 bytes all equal <paramref name="fill" />.</summary>
    public static HmacSigningKey CreateKey(string keyId, byte fill)
    {
        var material = new byte[HmacSigningKey.MinKeyBytes];
        Array.Fill(material, fill);
        return HmacSigningKey.TryCreate(keyId, material, out var key)
            ? key
            : throw new InvalidOperationException("The synthetic key is invalid.");
    }

    /// <summary>Creates a ring that signs with <paramref name="current" /> and still verifies with <paramref name="earlier" />.</summary>
    public static HmacKeyRing Ring(HmacSigningKey current, params HmacSigningKey[] earlier) =>
        HmacKeyRing.TryCreate(current, earlier, out var ring)
            ? ring
            : throw new InvalidOperationException("The synthetic key ring is invalid.");

    /// <summary>Restates the count, the hash and the tag of a changed export under <see cref="Key" />, as a holder of the key could.</summary>
    public static DocumentDispositionHistoryExport Resign(DocumentDispositionHistoryExport export)
    {
        var rehashed = Rehash(export);
        return rehashed with
        {
            AuthenticationTag = rehashed.ComputeAuthenticationTag(Key),
        };
    }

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
        return DocumentDispositionHistoryExport.From(DocumentDispositionTestData.Snapshot(backupPoint, watermark, placed, purged), exportedAt, Key).Value;
    }

    /// <summary>Restates the entry count and the content hash of a changed export and keeps its tag, as someone without the key would.</summary>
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
