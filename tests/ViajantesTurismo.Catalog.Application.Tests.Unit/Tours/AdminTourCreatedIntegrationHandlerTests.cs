using SharedKernel.EventSourcing;
using SharedKernel.Idempotency;
using SharedKernel.Testing;
using SharedKernel.Testing.Idempotency;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Domain.Tours;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

public sealed class AdminTourCreatedIntegrationHandlerTests
{
    [Fact]
    [Trait(TestTraitNames.CategoryName, "Regression")]
    public async Task Handle_uses_controlled_lease_and_completion_instants()
    {
        // Arrange
        var now = new DateTimeOffset(2030, 2, 3, 14, 0, 0, TimeSpan.Zero);
        var clock = new FakeTimeProvider(now);
        var scenario = AdminTourCreatedScenario.OnClock(clock, () => clock.CurrentInstant = now.AddMinutes(1));
        var integrationEvent = AdminTourCreatedScenario.Created("boundary", "Boundary", now);

        // Act
        await scenario.Handler.Handle(integrationEvent, TestContext.Current.CancellationToken);

        // Assert
        scenario.Idempotency.Calls.ShouldHaveSingleItem(call => call.Kind is IdempotencyStoreOperation.TryStart).At.ShouldBe(now);
        scenario.Idempotency.Entries.ShouldHaveSingleItem().CompletedAt.ShouldBe(now.AddMinutes(1));
    }

    [Fact]
    public async Task Handle_creates_a_draft_catalog_tour_stream()
    {
        // Arrange
        var scenario = AdminTourCreatedScenario.Fresh();
        var integrationEvent = AdminTourCreatedScenario.Created();

        // Act
        await scenario.Handler.Handle(integrationEvent, CancellationToken.None);

        // Assert
        scenario.EventStore.StreamId.ShouldBe(CatalogTourStreamIds.FromAdminTourId(integrationEvent.AdminTourId));
        scenario.EventStore.ExpectedRevision.ShouldBe(ExpectedStreamRevision.NoStream);
        var draftCreated = scenario.EventStore.Events.ShouldHaveSingleItem();
        var typedEvent = draftCreated.ShouldBeOfType<CatalogTourDraftCreated>();
        typedEvent.AdminTourId.ShouldBe(integrationEvent.AdminTourId);
        typedEvent.Identifier.ShouldBe(integrationEvent.Identifier);
        typedEvent.Title.ShouldBe(integrationEvent.Name);
        typedEvent.SourceEventId.ShouldBe(integrationEvent.EventId);
        scenario.Idempotency.Entries.ShouldHaveSingleItem().State.ShouldBe(IdempotencyEntryState.Completed);
    }

    [Fact]
    public async Task Handle_sanitizes_catalog_tour_identifier_and_title()
    {
        // Arrange
        var scenario = AdminTourCreatedScenario.Fresh();
        var integrationEvent = AdminTourCreatedScenario.Created("  andes\u0000   2026  ", "  Andes\u0001   2026  ");

        // Act
        await scenario.Handler.Handle(integrationEvent, CancellationToken.None);

        // Assert
        var draftCreated = scenario.EventStore.Events.ShouldHaveSingleItem();
        var typedEvent = draftCreated.ShouldBeOfType<CatalogTourDraftCreated>();
        typedEvent.Identifier.ShouldBe("andes 2026");
        typedEvent.Title.ShouldBe("Andes 2026");
    }

    [Fact]
    public async Task Handle_uses_an_ID_fallback_when_the_normalized_initial_slug_is_already_owned()
    {
        // Arrange
        var eventStore = new TestEventStore();
        eventStore.SeedTour(new CatalogTourDraftReadModel(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "TOUR-1", "Owner Tour", "tour-1", IsPublished: false, Position: 0,
            TimeProvider.System.GetUtcNow()));
        var handler = new AdminTourCreatedIntegrationHandler(eventStore);
        var integrationEvent = AdminTourCreatedScenario.Created("TOUR_1", "Second Tour");

        // Act
        await handler.Handle(integrationEvent, TestContext.Current.CancellationToken);

        // Assert
        var stream = await eventStore.Load(
            CatalogTourStreamIds.FromAdminTourId(integrationEvent.AdminTourId), afterRevision: null, TestContext.Current.CancellationToken);
        var draftCreated = stream.ShouldHaveSingleItem().Data.ShouldBeOfType<CatalogTourDraftCreated>();
        var createdTour = CatalogTour.Rehydrate([draftCreated]);
        createdTour.Slug.ShouldBe($"tour-{draftCreated.CatalogTourId:N}");
    }

    [Fact]
    public async Task Handle_ignores_duplicate_event_delivery()
    {
        // Arrange
        var scenario = AdminTourCreatedScenario.Fresh();
        var integrationEvent = AdminTourCreatedScenario.Created();

        // Act
        await scenario.Handler.Handle(integrationEvent, CancellationToken.None);
        await scenario.Handler.Handle(integrationEvent, CancellationToken.None);

        // Assert
        var draftCreated = scenario.EventStore.Events.ShouldHaveSingleItem();
        var typedEvent = draftCreated.ShouldBeOfType<CatalogTourDraftCreated>();
        typedEvent.SourceEventId.ShouldBe(integrationEvent.EventId);
        scenario.Idempotency.Entries.ShouldHaveSingleItem().State.ShouldBe(IdempotencyEntryState.Completed);
    }

    [Fact]
    [Trait(TestTraitNames.CapabilityName, TestTraitValues.IntegrationEventTransport)]
    public async Task Handle_surfaces_an_existing_started_entry_for_transport_retry()
    {
        // Arrange
        var scenario = AdminTourCreatedScenario.DeliveryInProgress();
        var integrationEvent = AdminTourCreatedScenario.Created();

        // Act
        Func<Task> handle = () => scenario.Handler.Handle(integrationEvent, CancellationToken.None).AsTask();

        // Assert
        var exception = await handle.ShouldThrow<InvalidOperationException>();
        exception.Message.ShouldContain("already being processed", StringComparison.Ordinal);
        scenario.EventStore.Events.ShouldBeEmpty();
        scenario.Idempotency.CompletedCount.ShouldBe(0);
    }

    [Fact]
    [Trait(TestTraitNames.CapabilityName, TestTraitValues.IntegrationEventTransport)]
    public async Task Handle_runs_again_when_a_failed_event_is_delivered_again()
    {
        // Arrange
        var scenario = AdminTourCreatedScenario.AppendFailsOnce();
        var integrationEvent = AdminTourCreatedScenario.Created();

        // Act
        Func<Task> firstAttempt = () => scenario.Handler.Handle(integrationEvent, CancellationToken.None).AsTask();
        _ = await firstAttempt.ShouldThrow<InvalidOperationException>();
        await scenario.Handler.Handle(integrationEvent, CancellationToken.None);

        // Assert
        scenario.EventStore.AppendAttempts.ShouldBe(2);
        scenario.EventStore.Events.ShouldHaveSingleItem();
        scenario.Idempotency.Entries.ShouldHaveSingleItem().State.ShouldBe(IdempotencyEntryState.Completed);
    }

    [Fact]
    [Trait(TestTraitNames.CapabilityName, TestTraitValues.IntegrationEventTransport)]
    public async Task Handle_completes_retry_when_append_succeeded_before_idempotency_completion_failed()
    {
        // Arrange
        var scenario = AdminTourCreatedScenario.CompletionFailsOnce();
        var integrationEvent = AdminTourCreatedScenario.Created();

        // Act
        Func<Task> firstAttempt = () => scenario.Handler.Handle(integrationEvent, CancellationToken.None).AsTask();
        _ = await firstAttempt.ShouldThrow<InvalidOperationException>();
        await scenario.Handler.Handle(integrationEvent, CancellationToken.None);

        // Assert
        scenario.EventStore.AppendAttempts.ShouldBe(2);
        var draftCreated = scenario.EventStore.Events.ShouldHaveSingleItem().ShouldBeOfType<CatalogTourDraftCreated>();
        draftCreated.SourceEventId.ShouldBe(integrationEvent.EventId);
        scenario.Idempotency.Entries.ShouldHaveSingleItem().State.ShouldBe(IdempotencyEntryState.Completed);
    }

    [Fact]
    [Trait(TestTraitNames.CapabilityName, TestTraitValues.IntegrationEventTransport)]
    public async Task Handle_preserves_conflict_when_existing_initial_event_has_a_different_source_event_ID()
    {
        // Arrange
        var eventStore = new CapturingEventStore();
        var integrationEvent = AdminTourCreatedScenario.Created();
        var streamId = CatalogTourStreamIds.FromAdminTourId(integrationEvent.AdminTourId);
        eventStore.AddReplayEvent(new EventEnvelope(
            streamId,
            1,
            StreamRevision.From(1),
            Guid.CreateVersion7(),
            typeof(CatalogTourDraftCreated).FullName ?? nameof(CatalogTourDraftCreated),
            new CatalogTourDraftCreated(
                Guid.CreateVersion7(),
                integrationEvent.AdminTourId,
                integrationEvent.Identifier,
                integrationEvent.Name,
                Guid.CreateVersion7(),
                integrationEvent.Identifier),
            TimeProvider.System.GetUtcNow()));
        var handler = new AdminTourCreatedIntegrationHandler(eventStore);

        // Act
        Func<Task> handle = () => handler.Handle(integrationEvent, CancellationToken.None).AsTask();
        var exception = await handle.ShouldThrow<ExpectedStreamRevisionConflictException>();

        // Assert
        exception.StreamId.ShouldBe(streamId);
        exception.ExpectedRevision.ShouldBe(ExpectedStreamRevision.NoStream);
        eventStore.Events.ShouldBeEmpty();
    }
}
