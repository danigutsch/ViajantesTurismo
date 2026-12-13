using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>Applies replayed disposition changes to a restored database inside the replay transaction.</summary>
public interface IDocumentRestoreReplayTarget
{
    /// <summary>Re-establishes a hold with its recorded identifier unless the restored state already has it.</summary>
    Task<DocumentReplayOutcome> RestoreHold(DocumentHoldPlacement placement, CancellationToken ct);

    /// <summary>Releases the hold as recorded, unless it is already released; a hold that is absent is <see cref="DocumentReplayOutcome.Missing" />.</summary>
    Task<DocumentReplayOutcome> ReleaseHold(Guid holdId, string releasedBy, string reasonCode, DateTimeOffset releasedAt, CancellationToken ct);

    /// <summary>
    /// Makes a recorded hold release request pending again unless the restored state already has the request. A hold that
    /// is absent or released, or that already has another pending request, is <see cref="DocumentReplayOutcome.Missing" />.
    /// </summary>
    Task<DocumentReplayOutcome> RestoreHoldReleaseRequest(DocumentHoldReleaseProposal proposal, CancellationToken ct);

    /// <summary>
    /// Removes a pending hold release request the history records as withdrawn. A request that is absent is
    /// <see cref="DocumentReplayOutcome.AlreadyApplied" />; a decided request is <see cref="DocumentReplayOutcome.Missing" />.
    /// </summary>
    Task<DocumentReplayOutcome> WithdrawHoldReleaseRequest(Guid requestId, CancellationToken ct);

    /// <summary>
    /// Decides a pending hold release request as the history records its approval. A request that is absent or already
    /// decided is <see cref="DocumentReplayOutcome.AlreadyApplied" />.
    /// </summary>
    Task<DocumentReplayOutcome> ApproveHoldReleaseRequest(Guid requestId, string approvedBy, DateTimeOffset approvedAt, int activeStaffCount, CancellationToken ct);

    /// <summary>Removes an unfinalized document revision the history records as removed, and its lineage when it becomes empty.</summary>
    Task<DocumentReplayOutcome> RemoveDraftRevision(Guid revisionId, CancellationToken ct);

    /// <summary>Removes a document audit record the history records as purged.</summary>
    Task<DocumentReplayOutcome> RemoveAuditRecord(Guid recordId, CancellationToken ct);

    /// <summary>Removes a document idempotency entry the history records as purged, identified by its stored scope and key.</summary>
    Task<DocumentReplayOutcome> RemoveIdempotencyEntry(string scope, string key, CancellationToken ct);

    /// <summary>
    /// Anonymizes a customer profile the history records as erased, with the recorded instant. A profile that is absent or
    /// already anonymized is <see cref="DocumentReplayOutcome.AlreadyApplied" />.
    /// </summary>
    Task<DocumentReplayOutcome> AnonymizeCustomer(Guid customerId, DateTimeOffset anonymizedAt, CancellationToken ct);

    /// <summary>
    /// Clears the staff free text of a booking the history records as covered by an erasure. A booking that is absent or has
    /// no staff text is <see cref="DocumentReplayOutcome.AlreadyApplied" />.
    /// </summary>
    Task<DocumentReplayOutcome> EraseBookingStaffText(Guid bookingId, CancellationToken ct);

    /// <summary>
    /// Finalizes a revision the history records as finalized when the restored draft renders the recorded content. A revision
    /// that already holds that content is <see cref="DocumentReplayOutcome.AlreadyApplied" />. A revision that is absent or
    /// renders other content is left unfinalized and is <see cref="DocumentReplayOutcome.RegenerationRequired" />; its
    /// lineage is marked when the restore holds it. A revision the restore finalized with other content is
    /// <see cref="DocumentReplayOutcome.Missing" />.
    /// </summary>
    Task<DocumentReplayOutcome> RestoreFinalization(DocumentFinalizationRecord finalization, CancellationToken ct);

    /// <summary>
    /// Voids a finalized revision the history records as voided, with the recorded reason and time. A revision that is absent
    /// or already voided, and a revision whose recorded finalization the restore could not reproduce, is
    /// <see cref="DocumentReplayOutcome.AlreadyApplied" />. Any other revision that was never finalized is
    /// <see cref="DocumentReplayOutcome.Missing" />.
    /// </summary>
    Task<DocumentReplayOutcome> RestoreVoid(DocumentVoidRecord voided, CancellationToken ct);

    /// <summary>
    /// Brings a data-subject request case to the state a recorded change left it in. A recorded opening creates a case the
    /// restore lacks. A case that already shows the change is <see cref="DocumentReplayOutcome.AlreadyApplied" />; a case
    /// that is absent, or not in the state the change starts from, is <see cref="DocumentReplayOutcome.Missing" />.
    /// </summary>
    Task<DocumentReplayOutcome> RestoreSubjectRequestChange(SubjectRequestRecordedChange change, CancellationToken ct);

    /// <summary>Stores the documents whose finalizations and voids this replay restored.</summary>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task that completes when the documents are saved.</returns>
    Task SaveDocuments(CancellationToken ct);
}
