using ViajantesTurismo.Admin.Application.Documents;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class PurgeExpiredDocumentAuditsCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 16, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_purges_expired_audit_records_using_the_current_UTC_time()
    {
        // Arrange
        var auditStore = new FakeDocumentAuditStore { PurgedCount = 3 };
        var handler = DocumentAuditTestData.CreatePurgeHandler(auditStore, new FakeUnitOfWork(), Now);

        // Act
        var counts = await handler.Handle(DocumentAuditTestData.CreatePurgeCommand(), TestContext.Current.CancellationToken);

        // Assert
        counts.Value.Purged.ShouldBe(3);
        auditStore.PurgeCalledAt.ShouldBe(Now.UtcDateTime);
    }

    [Fact]
    public async Task Handle_records_succeeded_purge_evidence_with_count_cutoff_actor_and_correlation()
    {
        // Arrange
        var auditStore = new FakeDocumentAuditStore { PurgedCount = 3 };
        var unitOfWork = new FakeUnitOfWork();
        var command = DocumentAuditTestData.CreatePurgeCommand();

        // Act
        await DocumentAuditTestData.CreatePurgeHandler(auditStore, unitOfWork, Now).Handle(command, TestContext.Current.CancellationToken);

        // Assert
        var evidence = auditStore.PurgeRecords.ShouldHaveSingleItem();
        evidence.Outcome.ShouldBe(DocumentAuditOutcome.Succeeded);
        evidence.PurgedCount.ShouldBe(3);
        evidence.RetentionCutoffUtc.ShouldBe(Now.UtcDateTime);
        evidence.OccurredAtUtc.ShouldBe(Now.UtcDateTime);
        evidence.ActorId.ShouldBe(command.AuditContext.ActorId);
        evidence.CorrelationId.ShouldBe(command.AuditContext.CorrelationId);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_records_evidence_when_nothing_was_purged()
    {
        // Arrange
        var auditStore = new FakeDocumentAuditStore { PurgedCount = 0 };

        // Act
        await DocumentAuditTestData.CreatePurgeHandler(auditStore, new FakeUnitOfWork(), Now).Handle(DocumentAuditTestData.CreatePurgeCommand(), TestContext.Current.CancellationToken);

        // Assert
        auditStore.PurgeRecords.ShouldHaveSingleItem().PurgedCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_claims_no_success_when_the_purge_fails()
    {
        // Arrange
        var failure = new InvalidOperationException("purge failed");
        var auditStore = new FakeDocumentAuditStore { PurgeFailure = failure };
        var unitOfWork = new FakeUnitOfWork();
        var handler = DocumentAuditTestData.CreatePurgeHandler(auditStore, unitOfWork, Now);

        // Act
        Func<Task> purge = () => handler.Handle(DocumentAuditTestData.CreatePurgeCommand(), TestContext.Current.CancellationToken).AsTask();
        var thrown = await purge.ShouldThrow<InvalidOperationException>();

        // Assert
        thrown.ShouldBeSameAs(failure);
        auditStore.PurgeRecords.ShouldBeEmpty();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Theory]
    [InlineData(DocumentAuditOutcome.Refused)]
    [InlineData(DocumentAuditOutcome.Rejected)]
    public async Task A_failed_purge_is_stored_as_evidence_without_counts(DocumentAuditOutcome outcome)
    {
        // Arrange
        var auditStore = new FakeDocumentAuditStore();
        var unitOfWork = new FakeUnitOfWork();
        var context = DocumentAuditTestData.CreateContext();
        var handler = new RecordFailedDocumentAuditPurgeCommandHandler(auditStore, unitOfWork, new FakeTimeProvider(Now));

        // Act
        var result = await handler.Handle(new RecordFailedDocumentAuditPurgeCommand(context, outcome), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var evidence = auditStore.PurgeRecords.ShouldHaveSingleItem();
        evidence.Outcome.ShouldBe(outcome);
        evidence.PurgedCount.ShouldBe(0);
        evidence.HeldCount.ShouldBe(0);
        evidence.ActorId.ShouldBe(context.ActorId);
        evidence.CorrelationId.ShouldBe(context.CorrelationId);
        evidence.RetentionCutoffUtc.ShouldBe(Now.UtcDateTime);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task A_failed_purge_with_an_unknown_outcome_is_rejected_and_stores_nothing()
    {
        // Arrange
        var auditStore = new FakeDocumentAuditStore();
        var handler = new RecordFailedDocumentAuditPurgeCommandHandler(auditStore, new FakeUnitOfWork(), new FakeTimeProvider(Now));

        // Act
        var result = await handler.Handle(
            new RecordFailedDocumentAuditPurgeCommand(DocumentAuditTestData.CreateContext(), (DocumentAuditOutcome)999), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        auditStore.PurgeRecords.ShouldBeEmpty();
    }
}
