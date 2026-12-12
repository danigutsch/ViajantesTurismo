using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Operations;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents.Tours;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.Operations;

[Trait(TestTraitNames.CategoryName, TestTraits.PersistenceCategory)]
public sealed class MessagingControlStoreTests
{
    private static readonly Guid Workflow = Guid.Parse("0190f7a4-5c2e-7d11-8a3b-4c5d6e7f8091");

    [Fact]
    public async Task A_request_ID_reused_for_another_intent_is_a_conflict_and_adds_no_audit()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = MessagingControlStoreScenario.Create();
        var requestId = Guid.CreateVersion7();
        await scenario.SeedAudit(MessagingControlStoreScenario.Command(MessagingControlAction.ExportDiagnostics, requestId), ct);

        // Act
        var result = await scenario.Apply(MessagingControlStoreScenario.Command(MessagingControlAction.RequeueCatalogDelivery, requestId), ct);
        var audits = await scenario.CountAudits(ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        audits.ShouldBe(1);
    }

    [Fact]
    public async Task An_exact_requeue_replay_succeeds_without_reading_the_delivery_or_adding_an_audit()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = MessagingControlStoreScenario.Create();
        var command = MessagingControlStoreScenario.Command(MessagingControlAction.RequeueCatalogDelivery, Guid.CreateVersion7());
        await scenario.SeedAudit(command, ct);

        // Act
        var result = await scenario.Apply(command, ct);
        var audits = await scenario.CountAudits(ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Ok);
        audits.ShouldBe(1);
    }

    [Theory]
    [InlineData(MessagingControlAction.ReadOutboxBody)]
    [InlineData(MessagingControlAction.ReadCatalogDeliveryBody)]
    [InlineData(MessagingControlAction.RequeueCatalogDelivery)]
    [InlineData(MessagingControlAction.ExportDiagnostics)]
    public async Task A_control_for_an_unknown_event_is_not_found_and_adds_no_audit(MessagingControlAction action)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = MessagingControlStoreScenario.Create();

        // Act
        var result = await scenario.Apply(MessagingControlStoreScenario.Command(action, Guid.CreateVersion7(), "missing-event"), ct);
        var audits = await scenario.CountAudits(ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        audits.ShouldBe(0);
    }

    [Fact]
    public async Task An_outbox_body_read_returns_the_stored_body_once_audited_and_again_on_replay()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = MessagingControlStoreScenario.Create();
        var eventId = await scenario.Enqueue("Synthetic tour", Workflow, ct);
        var command = MessagingControlStoreScenario.Command(MessagingControlAction.ReadOutboxBody, Guid.CreateVersion7(), eventId);

        // Act
        var first = await scenario.Apply(command, ct);
        var replay = await scenario.Apply(command, ct);
        var audits = await scenario.CountAudits(ct);

        // Assert
        first.Status.ShouldBe(ResultStatus.Ok);
        var body = first.Value.Body.ShouldNotBeNull();
        body.EventId.ShouldBe(eventId);
        body.EventType.ShouldBe(AdminTourCreatedIntegrationEvent.EventType);
        body.PayloadEncoding.ShouldBe("Json");
        body.Payload.ShouldContain("Synthetic tour", StringComparison.Ordinal);
        first.Value.Export.ShouldBeNull();
        replay.Value.Body.ShouldNotBeNull().ShouldBe(body);
        audits.ShouldBe(1);
    }

    [Fact]
    public async Task An_outbox_body_above_the_read_limit_is_a_conflict_and_adds_no_audit()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = MessagingControlStoreScenario.Create();
        var eventId = await scenario.Enqueue(new string('a', ContractConstants.MaxMessagingBodyLength), Workflow, ct);

        // Act
        var result = await scenario.Apply(
            MessagingControlStoreScenario.Command(MessagingControlAction.ReadOutboxBody, Guid.CreateVersion7(), eventId), ct);
        var audits = await scenario.CountAudits(ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("The stored message body exceeds the readable size.");
        audits.ShouldBe(0);
    }

    [Fact]
    public async Task Export_returns_the_retained_outbox_workflow_with_the_audit_time()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = MessagingControlStoreScenario.Create();
        var eventId = await scenario.Enqueue("Synthetic tour", Workflow, ct);

        // Act
        var result = await scenario.Apply(
            MessagingControlStoreScenario.Command(MessagingControlAction.ExportDiagnostics, Guid.CreateVersion7(), eventId), ct);
        var audits = await scenario.CountAudits(ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Ok);
        var export = result.Value.Export.ShouldNotBeNull();
        export.EventId.ShouldBe(eventId);
        export.ExportedAtUtc.ShouldBe(MessagingControlStoreScenario.Now);
        var outbox = export.Outbox.ShouldNotBeNull();
        outbox.EventId.ShouldBe(eventId);
        outbox.WorkflowCorrelationId.ShouldBe(Workflow);
        outbox.PublishedAt.ShouldBeNull();
        export.CatalogDeliveries.ShouldBeEmpty();
        audits.ShouldBe(1);
    }
}
