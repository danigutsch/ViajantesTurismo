using SharedKernel.Idempotency;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

public sealed class UnexpectedCancelledIdempotencyStore : IIdempotencyStore
{
    public ValueTask<IdempotencyStartResult> TryStart(
        IdempotencyOperation operation,
        DateTimeOffset startedAt,
        TimeSpan? lockDuration,
        CancellationToken ct) => throw new OperationCanceledException(ct);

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
        CancellationToken ct) => ValueTask.CompletedTask;

    public async ValueTask StageCompletion(
        IdempotencyOperation operation,
        DateTimeOffset completedAt,
        string? resultFingerprint,
        CancellationToken ct) => await Complete(operation, completedAt, resultFingerprint, ct);

    public ValueTask<IdempotencyEntry?> Get(
        IdempotencyOperation operation,
        CancellationToken ct) => ValueTask.FromResult<IdempotencyEntry?>(null);
}
