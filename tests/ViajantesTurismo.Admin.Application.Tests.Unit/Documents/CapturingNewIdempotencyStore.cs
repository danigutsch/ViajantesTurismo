using SharedKernel.Idempotency;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>
/// Idempotency store fake that starts a new entry (or reports a competing one) and captures start and completion arguments.
/// </summary>
/// <param name="competingEntry">An existing entry reported as already started, or null to start a new one.</param>
internal sealed class CapturingNewIdempotencyStore(IdempotencyEntry? competingEntry = null) : IIdempotencyStore
{
    private IdempotencyEntry? entry;

    /// <summary>Cancellation token passed to the last <c>Complete</c>.</summary>
    internal CancellationToken LastCompletionCancellationToken
    {
        get; private set;
    }

    /// <summary>Number of calls to <c>TryStart</c>.</summary>
    internal int TryStartCallCount
    {
        get; private set;
    }

    /// <summary>Operation passed to the last <c>TryStart</c>.</summary>
    internal IdempotencyOperation? StartedOperation
    {
        get; private set;
    }

    /// <summary>Start time passed to the last <c>TryStart</c>.</summary>
    internal DateTimeOffset? StartedAt
    {
        get; private set;
    }

    /// <summary>Lock duration passed to the last <c>TryStart</c>.</summary>
    internal TimeSpan? LockDuration
    {
        get; private set;
    }

    /// <summary>Number of calls to <c>Complete</c>.</summary>
    internal int CompletionCount
    {
        get; private set;
    }

    /// <summary>Operation passed to the last <c>Complete</c>.</summary>
    internal IdempotencyOperation? CompletedOperation
    {
        get; private set;
    }

    /// <summary>Completion time passed to the last <c>Complete</c>.</summary>
    internal DateTimeOffset? CompletedAt
    {
        get; private set;
    }

    /// <summary>Result fingerprint passed to the last <c>Complete</c>.</summary>
    internal string? ResultFingerprint
    {
        get; private set;
    }

    /// <summary>Retention owner of the started entry, or null when none was passed.</summary>
    internal string? StartedRetentionOwner
    {
        get; private set;
    }

    /// <summary>Captures the arguments, then reports the competing entry as already started or starts a new entry.</summary>
    public async ValueTask<IdempotencyStartResult> TryStart(
        IdempotencyOperation operation,
        DateTimeOffset startedAt,
        TimeSpan? lockDuration,
        CancellationToken ct) => await TryStart(operation, startedAt, lockDuration, retentionOwner: null, ct);

    /// <summary>Captures the arguments including the retention owner, then reports the competing entry or starts a new entry.</summary>
    public ValueTask<IdempotencyStartResult> TryStart(
        IdempotencyOperation operation,
        DateTimeOffset startedAt,
        TimeSpan? lockDuration,
        string? retentionOwner,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        TryStartCallCount++;
        StartedOperation = operation;
        StartedAt = startedAt;
        LockDuration = lockDuration;
        if (entry is not null)
        {
            return ValueTask.FromResult(IdempotencyStartResult.AlreadyStarted(entry));
        }

        if (competingEntry is not null)
        {
            entry = competingEntry;
            return ValueTask.FromResult(IdempotencyStartResult.AlreadyStarted(competingEntry));
        }

        StartedRetentionOwner = retentionOwner;
        entry = new IdempotencyEntry(
            operation,
            IdempotencyEntryState.Started,
            startedAt,
            null,
            null);
        return ValueTask.FromResult(IdempotencyStartResult.StartedNew());
    }

    /// <summary>Always throws because the command runner completes operations directly.</summary>
    public ValueTask StageCompletion(
        IdempotencyOperation operation,
        DateTimeOffset completedAt,
        string? resultFingerprint,
        CancellationToken ct) => throw new InvalidOperationException("The command runner completes operations directly.");

    /// <summary>Captures the completion arguments and stores a completed entry.</summary>
    public ValueTask Complete(
        IdempotencyOperation operation,
        DateTimeOffset completedAt,
        string? resultFingerprint,
        CancellationToken ct)
    {
        LastCompletionCancellationToken = ct;
        ct.ThrowIfCancellationRequested();
        CompletionCount++;
        CompletedOperation = operation;
        CompletedAt = completedAt;
        ResultFingerprint = resultFingerprint;
        entry = new IdempotencyEntry(
            operation,
            IdempotencyEntryState.Completed,
            StartedAt ?? completedAt,
            completedAt,
            resultFingerprint);
        return ValueTask.CompletedTask;
    }

    /// <summary>Returns the stored entry when it matches the operation, otherwise null.</summary>
    public ValueTask<IdempotencyEntry?> Get(
        IdempotencyOperation operation,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return ValueTask.FromResult(entry?.Operation == operation ? entry : null);
    }
}
