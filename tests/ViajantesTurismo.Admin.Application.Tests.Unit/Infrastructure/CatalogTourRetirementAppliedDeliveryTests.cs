extern alias AdminWorker;

using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Contracts.IntegrationEvents.Tours;
using RetirementAppliedHandler = AdminWorker::ViajantesTurismo.Admin.IntegrationEventWorker.CatalogTourRetirementAppliedIntegrationHandler;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

[Trait(TestTraitNames.CategoryName, TestTraits.PersistenceCategory)]
public sealed class CatalogTourRetirementAppliedDeliveryTests
{
    [Fact]
    public async Task A_delivered_catalog_acknowledgement_completes_the_retirement_it_names_at_the_time_it_occurred()
    {
        // Arrange
        var completion = new RecordingTourRetirementCompletion();
        var handler = new RetirementAppliedHandler(completion);
        var occurredAt = new DateTimeOffset(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);
        var delivered = new CatalogTourRetirementAppliedIntegrationEvent(Guid.CreateVersion7(), occurredAt, Guid.CreateVersion7(), Guid.CreateVersion7());

        // Act
        await handler.Handle(delivered, TestContext.Current.CancellationToken);

        // Assert
        completion.Applied.ShouldHaveSingleItem().ShouldBe((delivered.AdminTourId, delivered.RetirementId, occurredAt));
    }

    [Fact]
    public async Task A_delivery_without_an_event_is_refused_before_anything_is_recorded()
    {
        // Arrange
        var completion = new RecordingTourRetirementCompletion();
        var handler = new RetirementAppliedHandler(completion);

        // Act
        Func<Task> handle = async () => await handler.Handle(null!, TestContext.Current.CancellationToken);

        // Assert
        await handle.ShouldThrow<ArgumentNullException>();
        completion.Applied.ShouldBeEmpty();
    }
}
