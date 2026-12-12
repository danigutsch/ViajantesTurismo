using SharedKernel.Messaging.IntegrationEvents;

namespace ViajantesTurismo.Catalog.Testing.Infrastructure;

/// <summary>Outbox that discards enqueued integration events.</summary>
public sealed class TestIntegrationEventOutbox : IIntegrationEventOutbox
{
    /// <summary>Discards the event; throws only if cancellation was requested.</summary>
    public ValueTask Enqueue<TIntegrationEvent>(TIntegrationEvent integrationEvent, CancellationToken ct)
        where TIntegrationEvent : IIntegrationEvent
    {
        ct.ThrowIfCancellationRequested();
        return ValueTask.CompletedTask;
    }

    /// <summary>Discards the event and its workflow correlation; throws only if cancellation was requested.</summary>
    public async ValueTask Enqueue<TIntegrationEvent>(
        TIntegrationEvent integrationEvent, Guid workflowCorrelationId, CancellationToken ct)
        where TIntegrationEvent : IIntegrationEvent => await Enqueue(integrationEvent, ct);
}
