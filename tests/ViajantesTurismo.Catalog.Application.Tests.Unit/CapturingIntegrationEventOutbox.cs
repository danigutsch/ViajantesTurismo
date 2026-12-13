using SharedKernel.Messaging.IntegrationEvents;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

/// <summary>Integration event outbox that keeps the last enqueued event for assertions.</summary>
internal sealed class CapturingIntegrationEventOutbox : IIntegrationEventOutbox
{
    /// <summary>Gets the last enqueued event, or null when nothing was enqueued.</summary>
    public object? IntegrationEvent
    {
        get; private set;
    }

    /// <summary>Captures the event instead of persisting it.</summary>
    public ValueTask Enqueue<TIntegrationEvent>(TIntegrationEvent integrationEvent, CancellationToken ct)
        where TIntegrationEvent : IIntegrationEvent
    {
        ct.ThrowIfCancellationRequested();
        IntegrationEvent = integrationEvent;

        return ValueTask.CompletedTask;
    }

    /// <summary>Always throws because the captured event carries no workflow correlation.</summary>
    public ValueTask Enqueue<TIntegrationEvent>(
        TIntegrationEvent integrationEvent, Guid workflowCorrelationId, CancellationToken ct)
        where TIntegrationEvent : IIntegrationEvent => throw new NotSupportedException("This outbox does not record workflow correlation.");
}
