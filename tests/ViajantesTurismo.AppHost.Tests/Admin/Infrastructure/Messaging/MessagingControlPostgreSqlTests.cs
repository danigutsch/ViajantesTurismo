using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents;
using ViajantesTurismo.Admin.Application.Operations;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Messaging;

[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class MessagingControlPostgreSqlTests(AppHostPostgreSqlFixture fixture) : IClassFixture<AppHostPostgreSqlFixture>
{
    [Fact]
    public async Task Body_reads_return_the_stored_outbox_and_unfinished_delivery_bodies_and_audit_each_request_once()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var scenario = await MessagingControlPostgreSqlScenario.Create(database.ConnectionString, ct);
        var largeName = string.Concat(Enumerable.Repeat("Atlântico ", 5_500));
        var outboxEventId = await scenario.EnqueueOutbox(largeName, Guid.CreateVersion7(), ct);
        var storedOutboxPayload = await scenario.ReadStoredOutboxPayload(outboxEventId, ct);
        var deliveryEventId = Guid.CreateVersion7().ToString();
        var deliveryPayload = $$"""{"note":"{{new string('é', 1_100_000)}}"}""";
        await scenario.SeedCatalogDelivery(deliveryEventId, deliveryPayload, null, poisoned: true, processed: false, ct);
        var processedEventId = Guid.CreateVersion7().ToString();
        await scenario.SeedCatalogDelivery(processedEventId, """{"note":"processed"}""", null, poisoned: false, processed: true, ct);
        var outboxRequest = Guid.CreateVersion7();
        var deliveryRequest = Guid.CreateVersion7();

        // Act
        var outbox = await scenario.Apply(MessagingControlAction.ReadOutboxBody, outboxEventId, outboxRequest, ct);
        var outboxReplay = await scenario.Apply(MessagingControlAction.ReadOutboxBody, outboxEventId, outboxRequest, ct);
        var delivery = await scenario.Apply(MessagingControlAction.ReadCatalogDeliveryBody, deliveryEventId, deliveryRequest, ct);
        var deliveryReplay = await scenario.Apply(MessagingControlAction.ReadCatalogDeliveryBody, deliveryEventId, deliveryRequest, ct);
        var processed = await scenario.Apply(MessagingControlAction.ReadCatalogDeliveryBody, processedEventId, Guid.CreateVersion7(), ct);
        var outboxAudits = await scenario.ReadAudits(outboxEventId, ct);
        var deliveryAudits = await scenario.ReadAudits(deliveryEventId, ct);
        var processedAudits = await scenario.ReadAudits(processedEventId, ct);

        // Assert
        storedOutboxPayload.Length.ShouldBeGreaterThan(50_000);
        storedOutboxPayload.Length.ShouldBeLessThanOrEqualTo(IntegrationEventLimits.MaxPayloadBytes);
        outbox.IsSuccess.ShouldBeTrue(outbox.ErrorDetails?.Detail);
        var outboxBody = outbox.Value.Body.ShouldNotBeNull();
        outboxBody.EventId.ShouldBe(outboxEventId);
        outboxBody.PayloadEncoding.ShouldBe("Json");
        outboxBody.Payload.ShouldBe(storedOutboxPayload);
        outboxReplay.IsSuccess.ShouldBeTrue(outboxReplay.ErrorDetails?.Detail);
        outboxReplay.Value.Body.ShouldNotBeNull().Payload.ShouldBe(storedOutboxPayload);
        delivery.IsSuccess.ShouldBeTrue(delivery.ErrorDetails?.Detail);
        var deliveryBody = delivery.Value.Body.ShouldNotBeNull();
        deliveryBody.EventId.ShouldBe(deliveryEventId);
        deliveryBody.Payload.ShouldBe(deliveryPayload);
        deliveryReplay.Value.Body.ShouldNotBeNull().Payload.ShouldBe(deliveryPayload);
        processed.Status.ShouldBe(ResultStatus.NotFound);
        outboxAudits.ShouldHaveSingleItem().ShouldBe((outboxRequest, nameof(MessagingControlAction.ReadOutboxBody),
            MessagingControlPostgreSqlScenario.ActorId, MessagingControlPostgreSqlScenario.Reason));
        deliveryAudits.ShouldHaveSingleItem().ShouldBe((deliveryRequest, nameof(MessagingControlAction.ReadCatalogDeliveryBody),
            MessagingControlPostgreSqlScenario.ActorId, MessagingControlPostgreSqlScenario.Reason));
        processedAudits.ShouldBeEmpty();
    }

    [Fact]
    public async Task Requeue_returns_a_poisoned_delivery_to_pending_and_an_exact_replay_releases_nothing_more()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var scenario = await MessagingControlPostgreSqlScenario.Create(database.ConnectionString, ct);
        var eventId = Guid.CreateVersion7().ToString();
        await scenario.SeedCatalogDelivery(eventId, """{"note":"requeue"}""", null, poisoned: true, processed: false, ct);
        var request = new CatalogDeliveryRequest(eventId, null, null, null, null, 10);
        var terminal = await scenario.ReadCatalogDelivery(request, ct);
        var requestId = Guid.CreateVersion7();

        // Act
        var requeued = await scenario.Apply(MessagingControlAction.RequeueCatalogDelivery, eventId, requestId, ct);
        var (releasedPoisonedAt, releasedAttempts, releasedProcessedAt) = await scenario.ReadDeliveryState(eventId, ct);
        var pending = await scenario.ReadCatalogDelivery(request, ct);
        await scenario.PoisonCatalogDelivery(eventId, ct);
        var replay = await scenario.Apply(MessagingControlAction.RequeueCatalogDelivery, eventId, requestId, ct);
        var (replayPoisonedAt, replayAttempts, _) = await scenario.ReadDeliveryState(eventId, ct);
        var audits = await scenario.ReadAudits(eventId, ct);

        // Assert
        terminal.Rows.ShouldHaveSingleItem().TerminalAt.ShouldNotBeNull();
        requeued.IsSuccess.ShouldBeTrue(requeued.ErrorDetails?.Detail);
        releasedPoisonedAt.ShouldBeNull();
        releasedAttempts.ShouldBe(0);
        releasedProcessedAt.ShouldBeNull();
        var row = pending.Rows.ShouldHaveSingleItem();
        row.EventId.ShouldBe(eventId);
        row.TerminalAt.ShouldBeNull();
        row.Attempts.ShouldBe(0);
        row.NextAttemptAt.ShouldNotBeNull();
        replay.IsSuccess.ShouldBeTrue(replay.ErrorDetails?.Detail);
        replayPoisonedAt.ShouldNotBeNull();
        replayAttempts.ShouldBe(5);
        audits.ShouldHaveSingleItem().ShouldBe((requestId, nameof(MessagingControlAction.RequeueCatalogDelivery),
            MessagingControlPostgreSqlScenario.ActorId, MessagingControlPostgreSqlScenario.Reason));
    }

    [Fact]
    public async Task A_delivery_body_above_the_read_limit_is_a_conflict_and_adds_no_audit()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var scenario = await MessagingControlPostgreSqlScenario.Create(database.ConnectionString, ct);
        var eventId = Guid.CreateVersion7().ToString();
        var payload = $$"""{"note":"{{new string('x', ViajantesTurismo.Admin.Contracts.Application.ContractConstants.MaxMessagingBodyLength)}}"}""";
        await scenario.SeedCatalogDelivery(eventId, payload, null, poisoned: true, processed: false, ct);

        // Act
        var result = await scenario.Apply(MessagingControlAction.ReadCatalogDeliveryBody, eventId, Guid.CreateVersion7(), ct);
        var audits = await scenario.ReadAudits(eventId, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("The stored message body exceeds the readable size.");
        audits.ShouldBeEmpty();
    }

    [Fact]
    public async Task Requeue_of_a_retrying_delivery_is_a_conflict_and_adds_no_audit()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var scenario = await MessagingControlPostgreSqlScenario.Create(database.ConnectionString, ct);
        var eventId = Guid.CreateVersion7().ToString();
        await scenario.SeedCatalogDelivery(eventId, """{"note":"retrying"}""", null, poisoned: false, processed: false, ct);

        // Act
        var result = await scenario.Apply(MessagingControlAction.RequeueCatalogDelivery, eventId, Guid.CreateVersion7(), ct);
        var (poisonedAt, attempts, processedAt) = await scenario.ReadDeliveryState(eventId, ct);
        var audits = await scenario.ReadAudits(eventId, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        poisonedAt.ShouldBeNull();
        attempts.ShouldBe(5);
        processedAt.ShouldBeNull();
        audits.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_rejected_requeue_audit_rolls_back_the_release_in_the_same_transaction()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var scenario = await MessagingControlPostgreSqlScenario.Create(database.ConnectionString, ct);
        var eventId = Guid.CreateVersion7().ToString();
        await scenario.SeedCatalogDelivery(eventId, """{"note":"atomic"}""", null, poisoned: true, processed: false, ct);
        await scenario.RejectAuditFor(eventId, ct);

        // Act
        Func<Task> requeue = async () => await scenario.Apply(MessagingControlAction.RequeueCatalogDelivery, eventId, Guid.CreateVersion7(), ct);
        await requeue.ShouldThrow<DbUpdateException>();
        var (poisonedAt, attempts, _) = await scenario.ReadDeliveryState(eventId, ct);
        var audits = await scenario.ReadAudits(eventId, ct);

        // Assert
        poisonedAt.ShouldNotBeNull();
        attempts.ShouldBe(5);
        audits.ShouldBeEmpty();
    }

    [Fact]
    public async Task Export_returns_only_outbox_and_delivery_metadata_and_audits_an_exact_replay_once()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var scenario = await MessagingControlPostgreSqlScenario.Create(database.ConnectionString, ct);
        var workflow = Guid.CreateVersion7();
        const string bodyMarker = "synthetic-private-outbox-body";
        var eventId = await scenario.EnqueueOutbox(bodyMarker, workflow, ct);
        await scenario.SeedCatalogDelivery(eventId, """{"note":"synthetic-private-delivery-body"}""", workflow, poisoned: true, processed: false, ct);
        var requestId = Guid.CreateVersion7();

        // Act
        var export = await scenario.Apply(MessagingControlAction.ExportDiagnostics, eventId, requestId, ct);
        var replay = await scenario.Apply(MessagingControlAction.ExportDiagnostics, eventId, requestId, ct);
        var unknown = await scenario.Apply(MessagingControlAction.ExportDiagnostics, Guid.CreateVersion7().ToString(), Guid.CreateVersion7(), ct);
        var audits = await scenario.ReadAudits(eventId, ct);
        var columns = await scenario.ReadAuditColumns(ct);

        // Assert
        export.IsSuccess.ShouldBeTrue(export.ErrorDetails?.Detail);
        var diagnostics = export.Value.Export.ShouldNotBeNull();
        diagnostics.EventId.ShouldBe(eventId);
        var outbox = diagnostics.Outbox.ShouldNotBeNull();
        outbox.EventId.ShouldBe(eventId);
        outbox.WorkflowCorrelationId.ShouldBe(workflow);
        outbox.PublishedAt.ShouldBeNull();
        var delivery = diagnostics.CatalogDeliveries.ShouldHaveSingleItem();
        delivery.EventId.ShouldBe(eventId);
        delivery.WorkflowCorrelationId.ShouldBe(workflow);
        delivery.TerminalAt.ShouldNotBeNull();
        var json = JsonSerializer.Serialize(diagnostics);
        json.ShouldNotContain(bodyMarker, StringComparison.Ordinal);
        json.ShouldNotContain("synthetic-private-delivery-body", StringComparison.Ordinal);
        json.ShouldNotContain("synthetic-stored-consume-error", StringComparison.Ordinal);
        replay.IsSuccess.ShouldBeTrue(replay.ErrorDetails?.Detail);
        replay.Value.Export.ShouldNotBeNull().CatalogDeliveries.ShouldHaveSingleItem().EventId.ShouldBe(eventId);
        unknown.Status.ShouldBe(ResultStatus.NotFound);
        audits.ShouldHaveSingleItem().ShouldBe((requestId, nameof(MessagingControlAction.ExportDiagnostics),
            MessagingControlPostgreSqlScenario.ActorId, MessagingControlPostgreSqlScenario.Reason));
        columns.ShouldBe(["RequestId", "Action", "EventId", "ActorId", "Reason", "OccurredAtUtc", "ReleasedFailureAt"]);
    }
}
