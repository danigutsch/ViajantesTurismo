using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Operations;

/// <summary>Counts the replay operations it receives and reports each as applied.</summary>
internal sealed class CountingDocumentReplayTarget : IDocumentRestoreReplayTarget
{
    private int calls;

    /// <summary>Gets how many operations the target received.</summary>
    public int Calls => calls;

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> RestoreHold(DocumentHoldPlacement placement, CancellationToken ct) => await Count();

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> ReleaseHold(Guid holdId, string releasedBy, string reasonCode, DateTimeOffset releasedAt, CancellationToken ct) => await Count();

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> RestoreHoldReleaseRequest(DocumentHoldReleaseProposal proposal, CancellationToken ct) => await Count();

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> WithdrawHoldReleaseRequest(Guid requestId, CancellationToken ct) => await Count();

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> ApproveHoldReleaseRequest(
        Guid requestId, string approvedBy, DateTimeOffset approvedAt, int activeStaffCount, CancellationToken ct) => await Count();

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> RemoveDraftRevision(Guid revisionId, CancellationToken ct) => await Count();

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> RemoveAuditRecord(Guid recordId, CancellationToken ct) => await Count();

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> RemoveIdempotencyEntry(string scope, string key, CancellationToken ct) => await Count();

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> AnonymizeCustomer(Guid customerId, DateTimeOffset anonymizedAt, CancellationToken ct) => await Count();

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> EraseBookingStaffText(Guid bookingId, CancellationToken ct) => await Count();

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> RestoreFinalization(DocumentFinalizationRecord finalization, CancellationToken ct) => await Count();

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> RestoreVoid(DocumentVoidRecord voided, CancellationToken ct) => await Count();

    /// <inheritdoc />
    public async Task<DocumentReplayOutcome> RestoreSubjectRequestChange(SubjectRequestRecordedChange change, CancellationToken ct) => await Count();

    /// <summary>Saves nothing, because the target stores no document.</summary>
    public Task SaveDocuments(CancellationToken ct) => Task.CompletedTask;

    private Task<DocumentReplayOutcome> Count()
    {
        _ = Interlocked.Increment(ref calls);
        return Task.FromResult(DocumentReplayOutcome.Applied);
    }
}
