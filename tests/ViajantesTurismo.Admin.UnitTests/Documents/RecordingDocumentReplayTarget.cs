using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.UnitTests.Documents;

/// <summary>Records each replay operation it receives and answers with a configured outcome.</summary>
internal sealed class RecordingDocumentReplayTarget : IDocumentRestoreReplayTarget
{
    /// <summary>Gets the operations received, in order.</summary>
    public List<string> Calls { get; } = [];

    /// <summary>Gets or sets the outcome an operation returns unless <see cref="OutcomeByCall" /> names it.</summary>
    public DocumentReplayOutcome Outcome { get; set; } = DocumentReplayOutcome.Applied;

    /// <summary>Gets the outcomes of individual operations, keyed by the text <see cref="Calls" /> records for them.</summary>
    public Dictionary<string, DocumentReplayOutcome> OutcomeByCall { get; } = new(StringComparer.Ordinal);

    /// <summary>Gets the last placement passed to <see cref="RestoreHold" />.</summary>
    public DocumentHoldPlacement? RestoredPlacement
    {
        get; private set;
    }

    /// <summary>Gets the last proposal passed to <see cref="RestoreHoldReleaseRequest" />.</summary>
    public DocumentHoldReleaseProposal? RestoredProposal
    {
        get; private set;
    }

    /// <summary>Gets the last finalization passed to <see cref="RestoreFinalization" />.</summary>
    public DocumentFinalizationRecord? RestoredFinalization
    {
        get; private set;
    }

    /// <summary>Gets the last void passed to <see cref="RestoreVoid" />.</summary>
    public DocumentVoidRecord? RestoredVoid
    {
        get; private set;
    }

    /// <summary>Gets the last change passed to <see cref="RestoreSubjectRequestChange" />.</summary>
    public SubjectRequestRecordedChange? RestoredSubjectRequestChange
    {
        get; private set;
    }

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> RestoreHold(DocumentHoldPlacement placement, CancellationToken ct)
    {
        RestoredPlacement = placement;
        return Record($"restore-hold {placement.HoldId:N}");
    }

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> ReleaseHold(Guid holdId, string releasedBy, string reasonCode, DateTimeOffset releasedAt, CancellationToken ct) =>
        Record($"release-hold {holdId:N} {releasedBy} {reasonCode}");

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> RestoreHoldReleaseRequest(DocumentHoldReleaseProposal proposal, CancellationToken ct)
    {
        RestoredProposal = proposal;
        return Record($"restore-release-request {proposal.RequestId:N}");
    }

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> WithdrawHoldReleaseRequest(Guid requestId, CancellationToken ct) =>
        Record($"withdraw-release-request {requestId:N}");

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> ApproveHoldReleaseRequest(
        Guid requestId, string approvedBy, DateTimeOffset approvedAt, int activeStaffCount, CancellationToken ct) =>
        Record($"approve-release-request {requestId:N} {approvedBy} {activeStaffCount}");

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> RemoveDraftRevision(Guid revisionId, CancellationToken ct) => Record($"remove-draft {revisionId:N}");

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> RemoveAuditRecord(Guid recordId, CancellationToken ct) => Record($"remove-audit {recordId:N}");

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> RemoveIdempotencyEntry(string scope, string key, CancellationToken ct) =>
        Record($"remove-idempotency {scope} {key}");

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> AnonymizeCustomer(Guid customerId, DateTimeOffset anonymizedAt, CancellationToken ct) =>
        Record($"anonymize-customer {customerId:N} {anonymizedAt:O}");

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> EraseBookingStaffText(Guid bookingId, CancellationToken ct) => Record($"erase-booking-text {bookingId:N}");

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> RestoreFinalization(DocumentFinalizationRecord finalization, CancellationToken ct)
    {
        RestoredFinalization = finalization;
        return Record($"restore-finalization {finalization.RevisionId:N} {finalization.ContentSha256}");
    }

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> RestoreVoid(DocumentVoidRecord voided, CancellationToken ct)
    {
        RestoredVoid = voided;
        return Record($"restore-void {voided.RevisionId:N} {voided.Reason}");
    }

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> RestoreSubjectRequestChange(SubjectRequestRecordedChange change, CancellationToken ct)
    {
        RestoredSubjectRequestChange = change;
        return Record($"restore-subject-request {change.CaseId:N} {change.Action}");
    }

    private Task<DocumentReplayOutcome> Record(string call)
    {
        Calls.Add(call);
        return Task.FromResult(OutcomeByCall.GetValueOrDefault(call, Outcome));
    }
}
