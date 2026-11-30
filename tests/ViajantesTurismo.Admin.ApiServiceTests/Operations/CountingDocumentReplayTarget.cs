using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.ApiServiceTests.Operations;

/// <summary>Counts the replay operations it receives and reports each as applied.</summary>
internal sealed class CountingDocumentReplayTarget : IDocumentRestoreReplayTarget
{
    private int calls;

    /// <summary>Gets how many operations the target received.</summary>
    public int Calls => calls;

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> RestoreHold(DocumentHoldPlacement placement, CancellationToken ct) => Count();

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> ReleaseHold(Guid holdId, string releasedBy, string reasonCode, DateTimeOffset releasedAt, CancellationToken ct) => Count();

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> RestoreHoldReleaseRequest(DocumentHoldReleaseProposal proposal, CancellationToken ct) => Count();

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> WithdrawHoldReleaseRequest(Guid requestId, CancellationToken ct) => Count();

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> ApproveHoldReleaseRequest(
        Guid requestId, string approvedBy, DateTimeOffset approvedAt, int activeStaffCount, CancellationToken ct) => Count();

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> RemoveDraftRevision(Guid revisionId, CancellationToken ct) => Count();

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> RemoveAuditRecord(Guid recordId, CancellationToken ct) => Count();

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> RemoveIdempotencyEntry(string scope, string key, CancellationToken ct) => Count();

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> AnonymizeCustomer(Guid customerId, DateTimeOffset anonymizedAt, CancellationToken ct) => Count();

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> EraseBookingStaffText(Guid bookingId, CancellationToken ct) => Count();

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> RestoreFinalization(DocumentFinalizationRecord finalization, CancellationToken ct) => Count();

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> RestoreVoid(DocumentVoidRecord voided, CancellationToken ct) => Count();

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> RestoreSubjectRequestChange(SubjectRequestRecordedChange change, CancellationToken ct) => Count();

    private Task<DocumentReplayOutcome> Count()
    {
        _ = Interlocked.Increment(ref calls);
        return Task.FromResult(DocumentReplayOutcome.Applied);
    }
}
