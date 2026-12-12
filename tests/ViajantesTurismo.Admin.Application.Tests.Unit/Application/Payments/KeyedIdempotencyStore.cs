using SharedKernel.Idempotency;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>In-memory idempotency store that keeps one entry per operation, so several payment commands can run in one scenario.</summary>
internal sealed class KeyedIdempotencyStore : IIdempotencyStore
{
    private readonly Dictionary<IdempotencyOperation, IdempotencyEntry> _entries = [];

    /// <summary>Gets the number of operations whose completion was staged.</summary>
    public int CompletedCount => _entries.Values.Count(entry => entry.State == IdempotencyEntryState.Completed);

    /// <inheritdoc />
    public async ValueTask<IdempotencyStartResult> TryStart(IdempotencyOperation operation, DateTimeOffset startedAt, TimeSpan? lockDuration, CancellationToken ct) =>
        await TryStart(operation, startedAt, lockDuration, retentionOwner: null, ct);

    /// <inheritdoc />
    public ValueTask<IdempotencyStartResult> TryStart(
        IdempotencyOperation operation, DateTimeOffset startedAt, TimeSpan? lockDuration, string? retentionOwner, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (_entries.TryGetValue(operation, out var existing))
        {
            return ValueTask.FromResult(IdempotencyStartResult.AlreadyStarted(existing));
        }

        _entries[operation] = new IdempotencyEntry(operation, IdempotencyEntryState.Started, startedAt, null, null);
        return ValueTask.FromResult(IdempotencyStartResult.StartedNew());
    }

    /// <summary>Always throws because payment commands stage completion for the caller-owned unit of work.</summary>
    public ValueTask Complete(IdempotencyOperation operation, DateTimeOffset completedAt, string? resultFingerprint, CancellationToken ct) =>
        throw new InvalidOperationException("Payment command completion must be staged for the caller-owned unit of work.");

    /// <inheritdoc />
    public ValueTask StageCompletion(IdempotencyOperation operation, DateTimeOffset completedAt, string? resultFingerprint, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var startedAt = _entries.TryGetValue(operation, out var existing) ? existing.StartedAt : completedAt;
        _entries[operation] = new IdempotencyEntry(operation, IdempotencyEntryState.Completed, startedAt, completedAt, resultFingerprint);
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask<IdempotencyEntry?> Get(IdempotencyOperation operation, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return ValueTask.FromResult(_entries.GetValueOrDefault(operation));
    }
}
