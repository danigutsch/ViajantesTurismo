using Microsoft.Extensions.Options;
using SharedKernel.EventSourcing;
using SharedKernel.Idempotency;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents.Tours;
using ViajantesTurismo.Catalog.Application.IntegrationEvents;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Domain.Tours;
using ViajantesTurismo.Catalog.Testing.Infrastructure;
using ViajantesTurismo.Catalog.UnitTests.Endpoints;

namespace ViajantesTurismo.Catalog.UnitTests.ApplicationRules;

/// <summary>Verifies how the Catalog integration handlers behave when the stream or the duplicate journal pushes back.</summary>
public sealed class CatalogIntegrationHandlerResilienceTests
{
    [Fact]
    public async Task Retirement_is_retried_when_the_tour_stream_changes_concurrently()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var stored = new TestEventStore();
        var eventStore = new ConflictingOnceEventStore(stored);
        var retirements = new TestCatalogTourReadModelStore();
        var handler = new AdminTourRetiredIntegrationHandler(eventStore, retirements);
        var retired = new AdminTourRetiredIntegrationEvent(
            Guid.CreateVersion7(), TimeProvider.System.GetUtcNow(), Guid.CreateVersion7(), Guid.CreateVersion7());

        // Act
        await handler.Handle(retired, ct);
        var stream = await stored.Load(CatalogTourStreamIds.FromAdminTourId(retired.AdminTourId), afterRevision: null, ct);

        // Assert
        eventStore.AppendAttempts.ShouldBe(2);
        var envelope = stream.ShouldHaveSingleItem();
        envelope.Data.ShouldBe(new CatalogTourRetired(retired.AdminTourId, retired.RetirementId));
        envelope.CausationEventId.ShouldBe(retired.EventId);
        retirements.RetirementCount.ShouldBe(1);
    }

    [Fact]
    public async Task Retirement_surfaces_the_conflict_after_four_attempts_without_withdrawing_the_tour()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var retirements = new TestCatalogTourReadModelStore();
        var handler = new AdminTourRetiredIntegrationHandler(new ConflictingAppendEventStore(new TestEventStore()), retirements);
        var retired = new AdminTourRetiredIntegrationEvent(
            Guid.CreateVersion7(), TimeProvider.System.GetUtcNow(), Guid.CreateVersion7(), Guid.CreateVersion7());

        // Act
        Func<Task> handle = async () => await handler.Handle(retired, ct);

        // Assert
        await handle.ShouldThrow<ExpectedStreamRevisionConflictException>();
        retirements.RetirementCount.ShouldBe(0);
    }

    [Fact]
    public async Task Duplicate_delivery_is_skipped_even_when_the_duplicate_cannot_be_journaled()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var idempotencyStore = new CapturingIdempotencyStore();
        var eventStore = new CapturingEventStore();
        var recorder = new FailingCatalogInboxDuplicateRecorder();
        var handler = new IdempotentIntegrationHandler<AdminTourCreatedIntegrationEvent>(
            new AdminTourCreatedIntegrationHandler(eventStore, new TestCatalogTourSlugLock()),
            idempotencyStore,
            Options.Create(new IntegrationEventOptions()),
            TimeProvider.System,
            recorder);
        var created = new AdminTourCreatedIntegrationEvent(
            Guid.CreateVersion7(), TimeProvider.System.GetUtcNow(), Guid.CreateVersion7(), "andes-2026", "Andes 2026");
        await handler.Handle(created, ct);

        // Act
        await handler.Handle(created, ct);

        // Assert
        recorder.Attempts.ShouldBe(1);
        eventStore.Events.ShouldHaveSingleItem().ShouldBeOfType<CatalogTourDraftCreated>().SourceEventId.ShouldBe(created.EventId);
        idempotencyStore.CompletedState.ShouldBe(IdempotencyEntryState.Completed);
    }
}
