using SharedKernel.Idempotency;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;

/// <summary>Idempotency store that grants and records every claim and fails if a command completes one.</summary>
internal sealed class UncompletedDocumentIdempotencyStore : IIdempotencyStore
{
    private readonly List<IdempotencyOperation> claimedOperations = [];

    /// <summary>Gets the operations claimed so far.</summary>
    public IReadOnlyList<IdempotencyOperation> ClaimedOperations => claimedOperations;

    /// <summary>Reports no entry.</summary>
    public ValueTask<IdempotencyEntry?> Get(IdempotencyOperation operation, CancellationToken ct) =>
        ValueTask.FromResult<IdempotencyEntry?>(null);

    /// <summary>Grants and records the claim.</summary>
    public async ValueTask<IdempotencyStartResult> TryStart(IdempotencyOperation operation, DateTimeOffset startedAt, TimeSpan? lockDuration, CancellationToken ct) =>
        await TryStart(operation, startedAt, lockDuration, retentionOwner: null, ct);

    /// <summary>Grants and records the claim.</summary>
    public ValueTask<IdempotencyStartResult> TryStart(IdempotencyOperation operation, DateTimeOffset startedAt, TimeSpan? lockDuration, string? retentionOwner, CancellationToken ct)
    {
        claimedOperations.Add(operation);
        return ValueTask.FromResult(IdempotencyStartResult.StartedNew());
    }

    /// <summary>Always throws because a refused command must not complete its operation.</summary>
    public ValueTask Complete(IdempotencyOperation operation, DateTimeOffset completedAt, string? resultFingerprint, CancellationToken ct) =>
        throw new InvalidOperationException("A refused document command must not complete its idempotent operation.");

    /// <summary>Always throws because a refused command must not stage a completion.</summary>
    public ValueTask StageCompletion(IdempotencyOperation operation, DateTimeOffset completedAt, string? resultFingerprint, CancellationToken ct) =>
        throw new InvalidOperationException("A refused document command must not stage an idempotent completion.");
}
