using SharedKernel.Idempotency;
using ViajantesTurismo.Admin.Application.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Test data for document command idempotency over fake stores.</summary>
internal static class DocumentIdempotencyTestData
{
    private static readonly DateTimeOffset StartedAt = new(2026, 7, 22, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Creates a fresh idempotency key.</summary>
    internal static IdempotencyKey NewKey() => IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));

    /// <summary>Creates idempotency over a store that starts new operations.</summary>
    internal static DocumentCommandIdempotency Create() => Over(new CapturingNewIdempotencyStore());

    /// <summary>Creates idempotency over the given store.</summary>
    internal static DocumentCommandIdempotency Over(IIdempotencyStore store) => new(new IdempotentCommandRunner(store, TimeProvider.System));

    /// <summary>Creates idempotency over a completed entry that stored the document of an identical request.</summary>
    internal static DocumentCommandIdempotency CreateCompleted(
        IdempotencyScope scope, IdempotencyKey key, Guid documentId, string requestFingerprint) =>
        CreateCompletedWithFingerprint(scope, key, $"{requestFingerprint}:{documentId}");

    /// <summary>Creates idempotency over a completed entry carrying the given result fingerprint.</summary>
    internal static DocumentCommandIdempotency CreateCompletedWithFingerprint(
        IdempotencyScope scope, IdempotencyKey key, string? resultFingerprint) =>
        Over(new ExistingIdempotencyStore(new IdempotencyEntry(
            new IdempotencyOperation(scope, key), IdempotencyEntryState.Completed, StartedAt, StartedAt.AddMinutes(1), resultFingerprint)));

    /// <summary>Creates idempotency over an entry that another request still processes.</summary>
    internal static DocumentCommandIdempotency CreateStarted(IdempotencyScope scope, IdempotencyKey key) =>
        Over(new ExistingIdempotencyStore(new IdempotencyEntry(
            new IdempotencyOperation(scope, key), IdempotencyEntryState.Started, StartedAt, null, null)));
}
