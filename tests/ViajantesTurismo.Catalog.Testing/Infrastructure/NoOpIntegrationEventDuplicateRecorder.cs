using SharedKernel.Idempotency;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;

namespace ViajantesTurismo.Catalog.Testing.Infrastructure;

/// <summary>Leaves durable observations to the PostgreSQL acceptance tests.</summary>
public sealed class NoOpIntegrationEventDuplicateRecorder : IIntegrationEventDuplicateRecorder
{
    /// <summary>Gets the recorder used by the in-memory Catalog fixtures.</summary>
    public static NoOpIntegrationEventDuplicateRecorder Instance { get; } = new();

    /// <inheritdoc />
    public Task<bool> Record(IdempotencyScope inboxScope, Guid eventId, DateTimeOffset observedAt, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(false);
    }
}
