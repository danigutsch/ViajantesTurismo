using Microsoft.EntityFrameworkCore;
using SharedKernel.Messaging;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents.Tours;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

/// <summary>Assertions on what a domain event dispatch left behind.</summary>
internal static class DomainEventDispatchShouldExtensions
{
    /// <summary>
    /// Asserts that the dispatch created one handler, handled one event and disposed that handler under the given context.
    /// </summary>
    public static void ShouldHaveHandledOneEventAndDisposedItsHandlerWithin(this DomainEventDispatchLifecycleProbe probe, DbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(probe);

        probe.CreatedHandlers.ShouldHaveSingleItem();
        probe.HandledEvents.ShouldHaveSingleItem();
        var (_, currentContext) = probe.DisposedHandlers.ShouldHaveSingleItem();
        currentContext.ShouldBeSameAs(dbContext);
    }

    /// <summary>Asserts that the outbox message carries the admin tour-created event of the tour identifier.</summary>
    public static void ShouldCarryTourCreated(this EventEnvelope outboxMessage, string tourIdentifier)
    {
        ArgumentNullException.ThrowIfNull(outboxMessage);

        outboxMessage.EventType.ShouldBe(AdminTourCreatedIntegrationEvent.EventType);
        outboxMessage.Payload.ShouldContain(tourIdentifier, StringComparison.Ordinal);
    }
}
