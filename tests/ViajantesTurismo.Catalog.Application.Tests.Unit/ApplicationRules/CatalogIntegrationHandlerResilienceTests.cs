using SharedKernel.EventSourcing;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents.Tours;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Domain.Tours;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.ApplicationRules;

/// <summary>Verifies how the Catalog integration handlers behave when the stream or the duplicate journal pushes back.</summary>
public sealed class CatalogIntegrationHandlerResilienceTests
{
    [Fact]
    public async Task Retirement_fails_when_the_tour_changes_at_the_same_time_and_its_next_delivery_finishes_it()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var stored = new TestEventStore();
        var eventStore = new ConflictingOnceEventStore(stored);
        var retirements = new TestCatalogTourReadModelStore();
        var handler = new AdminTourRetiredIntegrationHandler(eventStore, retirements);
        var retired = new AdminTourRetiredIntegrationEvent(
            Guid.CreateVersion7(), TimeProvider.System.GetUtcNow(), Guid.CreateVersion7(), Guid.CreateVersion7());
        Func<Task> handle = async () => await handler.Handle(retired, ct);

        // Act
        await handle.ShouldThrow<ExpectedStreamRevisionConflictException>();
        var attemptsAfterConflict = eventStore.AppendAttempts;
        var withdrawalsAfterConflict = retirements.RetirementCount;
        await handler.Handle(retired, ct);
        var stream = await stored.Load(CatalogTourStreamIds.FromAdminTourId(retired.AdminTourId), afterRevision: null, ct);

        // Assert
        attemptsAfterConflict.ShouldBe(1);
        withdrawalsAfterConflict.ShouldBe(0);
        var envelope = stream.ShouldHaveSingleItem();
        envelope.Data.ShouldBe(new CatalogTourRetired(retired.AdminTourId, retired.RetirementId));
        envelope.CausationEventId.ShouldBe(retired.EventId);
        retirements.RetirementCount.ShouldBe(1);
    }
}
