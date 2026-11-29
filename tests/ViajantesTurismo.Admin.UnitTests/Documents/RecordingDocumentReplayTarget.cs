using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.UnitTests.Documents;

/// <summary>Records each replay operation it receives and answers with a configured outcome.</summary>
internal sealed class RecordingDocumentReplayTarget : IDocumentRestoreReplayTarget
{
    /// <summary>Gets the operations received, in order.</summary>
    public List<string> Calls { get; } = [];

    /// <summary>Gets or sets the outcome every operation returns.</summary>
    public DocumentReplayOutcome Outcome { get; set; } = DocumentReplayOutcome.Applied;

    /// <summary>Gets the last placement passed to <see cref="RestoreHold" />.</summary>
    public DocumentHoldPlacement? RestoredPlacement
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
    public Task<DocumentReplayOutcome> RemoveDraftRevision(Guid revisionId, CancellationToken ct) => Record($"remove-draft {revisionId:N}");

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> RemoveAuditRecord(Guid recordId, CancellationToken ct) => Record($"remove-audit {recordId:N}");

    /// <inheritdoc />
    public Task<DocumentReplayOutcome> RemoveIdempotencyEntry(string scope, string key, CancellationToken ct) =>
        Record($"remove-idempotency {scope} {key}");

    private Task<DocumentReplayOutcome> Record(string call)
    {
        Calls.Add(call);
        return Task.FromResult(Outcome);
    }
}
