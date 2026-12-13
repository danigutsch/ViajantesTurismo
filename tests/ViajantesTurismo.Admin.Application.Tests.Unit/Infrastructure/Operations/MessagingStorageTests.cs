using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Operations;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents.Tours;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.Operations;

[Trait(TestTraitNames.CategoryName, TestTraits.PersistenceCategory)]
public sealed class MessagingStorageTests
{
    private static readonly Guid Workflow = Guid.Parse("0190f7a4-5c2e-7d11-8a3b-4c5d6e7f8091");

    [Fact]
    public async Task The_retained_outbox_lookup_returns_the_recorded_workflow_and_applies_the_workflow_filter()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = MessagingStorageScenario.Create();
        var eventId = await scenario.Enqueue(Workflow, ct);
        var retained = new OutboxDeliveryRequest(eventId, null, null, null, null, 1) { IncludePublished = true };

        // Act
        var unfiltered = await scenario.WithQuery<IOutboxDeliveryQuery, GetOutboxDeliveryPageDto>(
            query => query.ReadOutboxDelivery(retained, ct));
        var matching = await scenario.WithQuery<IOutboxDeliveryQuery, GetOutboxDeliveryPageDto>(
            query => query.ReadOutboxDelivery(retained with { WorkflowCorrelationId = Workflow }, ct));
        var other = await scenario.WithQuery<IOutboxDeliveryQuery, GetOutboxDeliveryPageDto>(
            query => query.ReadOutboxDelivery(retained with { WorkflowCorrelationId = Guid.CreateVersion7() }, ct));

        // Assert
        var row = unfiltered.Rows.ShouldHaveSingleItem();
        row.EventId.ShouldBe(eventId);
        row.EventType.ShouldBe(AdminTourCreatedIntegrationEvent.EventType);
        row.WorkflowCorrelationId.ShouldBe(Workflow);
        row.PublishedAt.ShouldBeNull();
        unfiltered.IncludesPublished.ShouldBe(true);
        matching.Rows.ShouldHaveSingleItem().WorkflowCorrelationId.ShouldBe(Workflow);
        other.Rows.ShouldBeEmpty();
        other.IncludesPublished.ShouldBe(true);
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
        var page = await scenario.WithQuery<IOutboxDeliveryQuery, GetOutboxDeliveryPageDto>(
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
        var page = await scenario.WithQuery<ICatalogDeliveryQuery, GetCatalogDeliveryPageDto>(
            query => query.ReadCatalogDelivery(new CatalogDeliveryRequest(null, null, null, null, null, 25) { WorkflowCorrelationId = Workflow }, ct));

        // Assert
        page.Rows.ShouldBeEmpty();
        page.NextRecordedAt.ShouldBeNull();
    }
}
