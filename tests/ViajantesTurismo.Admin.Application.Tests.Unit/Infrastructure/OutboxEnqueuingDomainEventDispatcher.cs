using SharedKernel.Domain;
using SharedKernel.Messaging.IntegrationEvents;
using SharedKernel.Testing.Domain;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents.Tours;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

/// <summary>
/// Captures dispatched domain events and enqueues an admin tour-created integration event for each tour-created event.
/// </summary>
/// <param name="timeProvider">The clock used to stamp enqueued integration events.</param>
internal sealed class OutboxEnqueuingDomainEventDispatcher(TimeProvider timeProvider) : IDomainEventDispatcher
{
    private readonly RecordingDomainEventDispatcher recorder = new();

    /// <summary>
    /// Gets the events dispatched so far, in dispatch order.
    /// </summary>
    public IList<IDomainEvent> Dispatched => recorder.Dispatched;

    /// <summary>
    /// Gets the clock used to stamp enqueued integration events.
    /// </summary>
    public TimeProvider TimeProvider { get; } = timeProvider;

    /// <summary>
    /// Gets or sets the outbox that receives enqueued integration events; must be set before a tour-created event is dispatched.
    /// </summary>
    public IIntegrationEventOutbox? Outbox
    {
        get; set;
    }

    /// <inheritdoc />
    public async ValueTask Dispatch<TDomainEvent>(TDomainEvent domainEvent, CancellationToken ct)
        where TDomainEvent : IDomainEvent => await Dispatch((IDomainEvent)domainEvent, ct);

    /// <inheritdoc />
    public async ValueTask Dispatch(IDomainEvent domainEvent, CancellationToken ct)
    {
        await recorder.Dispatch(domainEvent, ct);

        if (domainEvent is not TourCreatedDomainEvent tourCreated)
        {
            return;
        }

        var outbox = Outbox.ShouldNotBeNull();
        await outbox.Enqueue(
            new AdminTourCreatedIntegrationEvent(
                Guid.CreateVersion7(),
                TimeProvider.GetUtcNow(),
                tourCreated.TourId,
                tourCreated.Identifier,
                tourCreated.Name),
            ct);
    }
}
