using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Operations;

namespace ViajantesTurismo.Admin.UnitTests.Infrastructure.Operations;

[Trait(TestTraitNames.CategoryName, TestTraits.PersistenceCategory)]
public sealed class MessagingStorageTests
{
    private static readonly Guid Workflow = Guid.Parse("0190f7a4-5c2e-7d11-8a3b-4c5d6e7f8091");

    [Fact]
    public async Task Retained_outbox_metadata_keeps_the_workflow_while_publication_is_pending()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = MessagingStorageScenario.Create();
        var eventId = await scenario.Enqueue(Workflow, ct);

        // Act
        var outbox = await scenario.WithStorage(storage => storage.ReadRetainedOutbox(eventId, ct));
        var missing = await scenario.WithStorage(storage => storage.ReadRetainedOutbox("missing-event", ct));
        var deliveries = await scenario.WithStorage(storage => storage.ReadCatalogDeliveries(eventId, ct));

        // Assert
        var row = outbox.ShouldNotBeNull();
        row.EventId.ShouldBe(eventId);
        row.EventType.ShouldBe(Admin.Contracts.IntegrationEvents.Tours.AdminTourCreatedIntegrationEvent.EventType);
        row.WorkflowCorrelationId.ShouldBe(Workflow);
        row.PublishedAt.ShouldBeNull();
        row.Attempts.ShouldBe(0);
        missing.ShouldBeNull();
        deliveries.ShouldBeEmpty();
    }

    [Fact]
    public async Task The_outbox_query_returns_only_the_requested_workflow()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = MessagingStorageScenario.Create();
        var matching = await scenario.Enqueue(Workflow, ct);
        await scenario.Enqueue(Guid.CreateVersion7(), ct);

        // Act
        var page = await scenario.WithQuery<IOutboxDeliveryQuery, Admin.Contracts.Application.GetOutboxDeliveryPageDto>(
            query => query.ReadOutboxDelivery(new OutboxDeliveryRequest(null, null, null, null, null, 25) { WorkflowCorrelationId = Workflow }, ct));

        // Assert
        var row = page.Rows.ShouldHaveSingleItem();
        row.EventId.ShouldBe(matching);
        row.WorkflowCorrelationId.ShouldBe(Workflow);
        page.NextStorageId.ShouldBeNull();
    }

    [Fact]
    public async Task The_delivery_query_applies_the_workflow_to_the_catalog_transport()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = MessagingStorageScenario.Create();

        // Act
        var page = await scenario.WithQuery<ICatalogDeliveryQuery, Admin.Contracts.Application.GetCatalogDeliveryPageDto>(
            query => query.ReadCatalogDelivery(new CatalogDeliveryRequest(null, null, null, null, null, 25) { WorkflowCorrelationId = Workflow }, ct));

        // Assert
        page.Rows.ShouldBeEmpty();
        page.NextRecordedAt.ShouldBeNull();
    }
}
