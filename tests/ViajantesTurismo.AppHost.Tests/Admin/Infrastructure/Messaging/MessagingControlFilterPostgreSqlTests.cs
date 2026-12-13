using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Operations;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Messaging;

[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class MessagingControlFilterPostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task An_exact_outbox_lookup_returns_the_event_only_when_every_other_filter_also_matches()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var scenario = await MessagingControlPostgreSqlScenario.Create(database.ConnectionString, ct);
        var workflow = Guid.CreateVersion7();
        var eventId = await scenario.EnqueueOutbox("Filtered tour", workflow, ct);
        var exact = new OutboxDeliveryRequest(eventId, null, null, null, null, 10);
        var stored = (await scenario.ReadOutboxDelivery(exact, ct)).Rows.ShouldHaveSingleItem();

        // Act
        var matching = await scenario.ReadOutboxDelivery(
            new OutboxDeliveryRequest(eventId, stored.EventType, stored.RecordedAt, null, null, 10) { WorkflowCorrelationId = workflow }, ct);
        var otherType = await scenario.ReadOutboxDelivery(exact with
        {
            EventType = stored.EventType + ".other"
        }, ct);
        var recordedLater = await scenario.ReadOutboxDelivery(exact with
        {
            RecordedSince = stored.RecordedAt.AddMinutes(1)
        }, ct);
        var otherWorkflow = await scenario.ReadOutboxDelivery(exact with
        {
            WorkflowCorrelationId = Guid.CreateVersion7()
        }, ct);
        var unknownEvent = await scenario.ReadOutboxDelivery(exact with
        {
            EventId = Guid.CreateVersion7().ToString()
        }, ct);

        // Assert
        matching.Rows.ShouldHaveSingleItem().EventId.ShouldBe(eventId);
        otherType.Rows.ShouldBeEmpty();
        recordedLater.Rows.ShouldBeEmpty();
        otherWorkflow.Rows.ShouldBeEmpty();
        unknownEvent.Rows.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_control_outside_the_supported_actions_is_not_found_and_leaves_no_audit()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var scenario = await MessagingControlPostgreSqlScenario.Create(database.ConnectionString, ct);
        var eventId = await scenario.EnqueueOutbox("Unsupported control", Guid.CreateVersion7(), ct);

        // Act
        var result = await scenario.Apply((MessagingControlAction)999, eventId, Guid.CreateVersion7(), ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        var audits = await scenario.ReadAudits(eventId, ct);
        audits.ShouldBeEmpty();
    }
}
