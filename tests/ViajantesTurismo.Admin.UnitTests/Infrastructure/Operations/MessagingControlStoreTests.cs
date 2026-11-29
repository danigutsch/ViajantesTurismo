using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Operations;

namespace ViajantesTurismo.Admin.UnitTests.Infrastructure.Operations;

[Trait(TestTraitNames.CategoryName, TestTraits.PersistenceCategory)]
public sealed class MessagingControlStoreTests
{
    private const string EventId = "event-1";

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
    public async Task An_exact_requeue_replay_succeeds_without_a_second_release_or_audit()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var storage = new RecordingMessagingStorage { Deliveries = [RecordingMessagingStorage.Delivery(EventId, terminal: true)] };
        await using var scenario = MessagingControlStoreScenario.Create(storage);
        var command = MessagingControlStoreScenario.Command(MessagingControlAction.RequeueCatalogDelivery, Guid.CreateVersion7());
        await scenario.SeedAudit(command, ct);

        // Act
        var result = await scenario.Apply(command, ct);
        var audits = await scenario.CountAudits(ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Ok);
        audits.ShouldBe(1);
        storage.Released.ShouldBeEmpty();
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

    [Theory]
    [InlineData(MessagingControlAction.ReadOutboxBody)]
    [InlineData(MessagingControlAction.ReadCatalogDeliveryBody)]
    public async Task A_body_read_returns_the_stored_body_once_audited_and_again_on_replay(MessagingControlAction action)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var storage = new RecordingMessagingStorage
        {
            OutboxBody = RecordingMessagingStorage.Body(EventId),
            DeliveryBody = RecordingMessagingStorage.Body(EventId),
        };
        await using var scenario = MessagingControlStoreScenario.Create(storage);
        var command = MessagingControlStoreScenario.Command(action, Guid.CreateVersion7(), EventId);

        // Act
        var first = await scenario.Apply(command, ct);
        var replay = await scenario.Apply(command, ct);
        var audits = await scenario.CountAudits(ct);

        // Assert
        first.Status.ShouldBe(ResultStatus.Ok);
        var body = first.Value.Body.ShouldNotBeNull();
        body.EventId.ShouldBe(EventId);
        body.Payload.ShouldBe("""{"name":"synthetic"}""");
        body.DataContentType.ShouldBe("application/json");
        body.PayloadEncoding.ShouldBe("Json");
        first.Value.Export.ShouldBeNull();
        var replayed = replay.Value.Body.ShouldNotBeNull();
        replayed.ShouldBe(body);
        audits.ShouldBe(1);
    }

    [Fact]
    public async Task Requeue_releases_a_terminal_delivery_at_the_audited_time()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var storage = new RecordingMessagingStorage { Deliveries = [RecordingMessagingStorage.Delivery(EventId, terminal: true)] };
        await using var scenario = MessagingControlStoreScenario.Create(storage);

        // Act
        var result = await scenario.Apply(
            MessagingControlStoreScenario.Command(MessagingControlAction.RequeueCatalogDelivery, Guid.CreateVersion7(), EventId), ct);
        var audits = await scenario.CountAudits(ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Ok);
        storage.Released.ShouldBe([(EventId, MessagingControlStoreScenario.Now)]);
        audits.ShouldBe(1);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Requeue_of_a_retrying_or_unreleased_delivery_is_a_conflict_and_adds_no_audit(bool terminal, bool releases)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var storage = new RecordingMessagingStorage
        {
            Deliveries = [RecordingMessagingStorage.Delivery(EventId, terminal)],
            Releases = releases,
        };
        await using var scenario = MessagingControlStoreScenario.Create(storage);

        // Act
        var result = await scenario.Apply(
            MessagingControlStoreScenario.Command(MessagingControlAction.RequeueCatalogDelivery, Guid.CreateVersion7(), EventId), ct);
        var audits = await scenario.CountAudits(ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        storage.Released.Count.ShouldBe(terminal ? 1 : 0);
        audits.ShouldBe(0);
    }

    [Fact]
    public async Task Export_combines_retained_outbox_and_delivery_metadata_with_the_audit_time()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var delivery = RecordingMessagingStorage.Delivery(EventId, terminal: true);
        var storage = new RecordingMessagingStorage { Deliveries = [delivery] };
        await using var scenario = MessagingControlStoreScenario.Create(storage);

        // Act
        var result = await scenario.Apply(
            MessagingControlStoreScenario.Command(MessagingControlAction.ExportDiagnostics, Guid.CreateVersion7(), EventId), ct);
        var audits = await scenario.CountAudits(ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Ok);
        var export = result.Value.Export.ShouldNotBeNull();
        export.EventId.ShouldBe(EventId);
        export.ExportedAtUtc.ShouldBe(MessagingControlStoreScenario.Now);
        export.Outbox.ShouldBeNull();
        export.CatalogDeliveries.ShouldHaveSingleItem().ShouldBe(delivery);
        audits.ShouldBe(1);
    }
}
