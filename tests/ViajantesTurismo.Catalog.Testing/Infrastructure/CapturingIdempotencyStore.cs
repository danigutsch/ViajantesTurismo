using SharedKernel.Idempotency;

namespace ViajantesTurismo.Catalog.Testing.Infrastructure;

public sealed class CapturingIdempotencyStore(
    bool started = true,
    IdempotencyEntryState existingState = IdempotencyEntryState.Completed,
    int completeFailures = 0) : IIdempotencyStore
{
    private readonly Dictionary<IdempotencyOperation, IdempotencyEntry> entries = [];
    private int remainingCompleteFailures = completeFailures;

    public IdempotencyEntryState? CompletedState
    {
        get; private set;
    }

    public DateTimeOffset? StartedAt
    {
        get; private set;
    }

    public DateTimeOffset? CompletedAt
    {
        get; private set;
    }

    public ValueTask<IdempotencyStartResult> TryStart(
        IdempotencyOperation operation,
        DateTimeOffset startedAt,
        TimeSpan? lockDuration,
        CancellationToken ct)
    {
        StartedAt = startedAt;

        if (entries.TryGetValue(operation, out var existingEntry)
            && (existingEntry.State is IdempotencyEntryState.Completed || existingEntry.StartedAt + lockDuration > startedAt))
        {
            return ValueTask.FromResult(IdempotencyStartResult.AlreadyStarted(existingEntry));
        }

        if (!started)
        {
            var existing = new IdempotencyEntry(
                operation,
                existingState,
                startedAt,
                existingState is IdempotencyEntryState.Completed ? startedAt : null,
                ResultFingerprint: null);
            entries.Add(operation, existing);

            return ValueTask.FromResult(IdempotencyStartResult.AlreadyStarted(existing));
        }

        entries[operation] = new IdempotencyEntry(
            operation,
            IdempotencyEntryState.Started,
            startedAt,
            CompletedAt: null,
            ResultFingerprint: null);

        return ValueTask.FromResult(IdempotencyStartResult.StartedNew());
    }

    /// <summary>Always throws because Catalog records no retention owner.</summary>
    public ValueTask<IdempotencyStartResult> TryStart(
        IdempotencyOperation operation,
        DateTimeOffset startedAt,
        TimeSpan? lockDuration,
        string? retentionOwner,
        CancellationToken ct) => throw new NotSupportedException("The Catalog inbox records no retention owner.");

    public ValueTask Complete(
        IdempotencyOperation operation,
        DateTimeOffset completedAt,
        string? resultFingerprint,
        CancellationToken ct)
    {
        if (remainingCompleteFailures > 0)
        {
            remainingCompleteFailures--;
            throw new InvalidOperationException("complete failed");
        }

        CompletedAt = completedAt;
        CompletedState = IdempotencyEntryState.Completed;
        entries[operation] = new IdempotencyEntry(
            operation,
            IdempotencyEntryState.Completed,
            completedAt,
            completedAt,
            resultFingerprint);

        return ValueTask.CompletedTask;
    }

    public async ValueTask StageCompletion(
        IdempotencyOperation operation,
        DateTimeOffset completedAt,
        string? resultFingerprint,
        CancellationToken ct) => await Complete(operation, completedAt, resultFingerprint, ct);

    public ValueTask<IdempotencyEntry?> Get(
        IdempotencyOperation operation,
        CancellationToken ct)
    {
        entries.TryGetValue(operation, out var entry);

        return ValueTask.FromResult(entry);
    }
}
