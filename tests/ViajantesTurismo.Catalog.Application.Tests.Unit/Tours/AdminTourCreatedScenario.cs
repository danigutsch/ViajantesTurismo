using SharedKernel.Idempotency;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using ViajantesTurismo.Catalog.Testing.Infrastructure;
using SharedKernel.Testing.Idempotency;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents.Tours;
using ViajantesTurismo.Catalog.Application.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

/// <summary>Wires the Admin tour created handler behind the idempotency guard over in-memory stores.</summary>
internal sealed class AdminTourCreatedScenario
{
    private AdminTourCreatedScenario(CapturingEventStore eventStore, InMemoryIdempotencyStore idempotency, TimeProvider clock)
    {
        EventStore = eventStore;
        Idempotency = idempotency;
        Handler = new IdempotentIntegrationHandler<AdminTourCreatedIntegrationEvent>(
            new AdminTourCreatedIntegrationHandler(eventStore),
            idempotency,
            clock,
            NoOpIntegrationEventDuplicateRecorder.Instance,
            CatalogIdempotencyOptions.Instance);
    }

    /// <summary>Gets the event store the handler appends to.</summary>
    internal CapturingEventStore EventStore
    {
        get;
    }

    /// <summary>Gets the idempotency store that guards the handler.</summary>
    internal InMemoryIdempotencyStore Idempotency
    {
        get;
    }

    /// <summary>Gets the guarded handler under test.</summary>
    internal IdempotentIntegrationHandler<AdminTourCreatedIntegrationEvent> Handler
    {
        get;
    }

    /// <summary>Creates a scenario in which every store accepts its first request.</summary>
    internal static AdminTourCreatedScenario Fresh() => new(new CapturingEventStore(), new InMemoryIdempotencyStore(), TimeProvider.System);

    /// <summary>Creates a scenario in which the first append to the event store fails.</summary>
    internal static AdminTourCreatedScenario AppendFailsOnce() =>
        new(new CapturingEventStore(appendFailures: 1), new InMemoryIdempotencyStore(), TimeProvider.System);

    /// <summary>Creates a scenario in which the first completion of the idempotency entry fails.</summary>
    internal static AdminTourCreatedScenario CompletionFailsOnce()
    {
        var idempotency = new InMemoryIdempotencyStore();
        idempotency.FailNext(IdempotencyStoreOperation.Complete, new InvalidOperationException("complete failed"));
        return new AdminTourCreatedScenario(new CapturingEventStore(), idempotency, TimeProvider.System);
    }

    /// <summary>Creates a scenario in which an earlier delivery of the event is still being processed.</summary>
    internal static AdminTourCreatedScenario DeliveryInProgress()
    {
        var idempotency = new InMemoryIdempotencyStore();
        idempotency.ConflictNext(IdempotencyEntryState.Started);
        return new AdminTourCreatedScenario(new CapturingEventStore(), idempotency, TimeProvider.System);
    }

    /// <summary>Creates a scenario that runs on the clock and lets the test move the clock when the append happens.</summary>
    internal static AdminTourCreatedScenario OnClock(TimeProvider clock, Action onAppend) =>
        new(new CapturingEventStore
        {
            OnAppend = onAppend
        }, new InMemoryIdempotencyStore(), clock);

    /// <summary>Creates the event that announces a new Admin tour.</summary>
    internal static AdminTourCreatedIntegrationEvent Created(string identifier = "andes-2026", string name = "Andes 2026", DateTimeOffset? occurredAt = null) =>
        new(Guid.CreateVersion7(), occurredAt ?? TimeProvider.System.GetUtcNow(), Guid.CreateVersion7(), identifier, name);
}
