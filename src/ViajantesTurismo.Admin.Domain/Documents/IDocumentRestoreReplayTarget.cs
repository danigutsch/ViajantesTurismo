namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>Applies replayed disposition changes to a restored database inside the replay transaction.</summary>
public interface IDocumentRestoreReplayTarget
{
    /// <summary>Re-establishes a hold with its recorded identifier unless the restored state already has it.</summary>
    Task<DocumentReplayOutcome> RestoreHold(DocumentHoldPlacement placement, CancellationToken ct);

    /// <summary>Releases the hold as recorded, unless it is already released; a hold that is absent is <see cref="DocumentReplayOutcome.Missing" />.</summary>
    Task<DocumentReplayOutcome> ReleaseHold(Guid holdId, string releasedBy, string reasonCode, DateTimeOffset releasedAt, CancellationToken ct);

    /// <summary>Removes an unfinalized document revision the history records as removed, and its lineage when it becomes empty.</summary>
    Task<DocumentReplayOutcome> RemoveDraftRevision(Guid revisionId, CancellationToken ct);

    /// <summary>Removes a document audit record the history records as purged.</summary>
    Task<DocumentReplayOutcome> RemoveAuditRecord(Guid recordId, CancellationToken ct);

    /// <summary>Removes a document idempotency entry the history records as purged, identified by its stored scope and key.</summary>
    Task<DocumentReplayOutcome> RemoveIdempotencyEntry(string scope, string key, CancellationToken ct);
}
