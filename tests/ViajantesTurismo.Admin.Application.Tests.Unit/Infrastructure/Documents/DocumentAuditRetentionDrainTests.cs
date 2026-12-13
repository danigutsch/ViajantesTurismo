using SharedKernel.BuildingBlocks;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.Documents;

[TestFocus(TestFocus.CoreBehavior)]
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentAuditRetentionDrainTests
{
    [Fact]
    public async Task RunBatch_purges_expired_audit_records_through_the_generated_mediator()
    {
        // Arrange
        var now = new DateTimeOffset(2026, 7, 16, 12, 0, 0, TimeSpan.Zero);
        await using var fixture = DocumentAuditRetentionDrainFixture.Create(now, 2);

        // Act
        var removedCount = await fixture.RunBatch(TestContext.Current.CancellationToken);

        // Assert
        removedCount.ShouldBe(2);
        fixture.AuditStore.PurgeCalledAt.ShouldBe(now.UtcDateTime);
    }

    [Fact]
    public async Task A_failed_purge_records_rejected_evidence_and_fails_the_batch()
    {
        // Arrange
        var now = new DateTimeOffset(2026, 7, 16, 12, 0, 0, TimeSpan.Zero);
        var failure = new InvalidOperationException("purge failed");
        await using var fixture = DocumentAuditRetentionDrainFixture.Create(now, 0, failure);

        // Act
        Func<Task> purge = () => fixture.RunBatch(TestContext.Current.CancellationToken).AsTask();
        var thrown = await purge.ShouldThrow<InvalidOperationException>();

        // Assert
        thrown.ShouldBeSameAs(failure);
        fixture.AuditStore.PurgeRecords.ShouldHaveSingleItem().Outcome.ShouldBe(DocumentAuditOutcome.Rejected);
    }

    [Fact]
    public async Task A_purge_that_loses_a_race_records_rejected_evidence_and_fails_the_batch()
    {
        // Arrange
        var now = new DateTimeOffset(2026, 7, 16, 12, 0, 0, TimeSpan.Zero);
        await using var fixture = DocumentAuditRetentionDrainFixture.Create(now, 0, new ConcurrencyConflictException());

        // Act
        Func<Task> purge = () => fixture.RunBatch(TestContext.Current.CancellationToken).AsTask();
        var thrown = await purge.ShouldThrow<InvalidOperationException>();

        // Assert
        thrown.Message.ShouldBe("The document retention command PurgeExpiredDocumentAuditsCommand failed: concurrency_conflict.");
        fixture.AuditStore.PurgeRecords.ShouldHaveSingleItem().Outcome.ShouldBe(DocumentAuditOutcome.Rejected);
    }

    [Fact]
    public async Task Both_failures_surface_when_the_evidence_of_a_failed_purge_cannot_be_saved()
    {
        // Arrange
        var now = new DateTimeOffset(2026, 7, 16, 12, 0, 0, TimeSpan.Zero);
        var purgeFailure = new InvalidOperationException("purge failed");
        var evidenceFailure = new InvalidOperationException("evidence failed");
        await using var fixture = DocumentAuditRetentionDrainFixture.Create(now, 0, purgeFailure, evidenceFailure);

        // Act
        Func<Task> purge = () => fixture.RunBatch(TestContext.Current.CancellationToken).AsTask();
        var thrown = await purge.ShouldThrow<AggregateException>();

        // Assert
        thrown.InnerExceptions.ShouldBe([purgeFailure, evidenceFailure]);
    }

    [Fact]
    public async Task A_canceled_purge_records_no_failure()
    {
        // Arrange
        var now = new DateTimeOffset(2026, 7, 16, 12, 0, 0, TimeSpan.Zero);
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await using var fixture = DocumentAuditRetentionDrainFixture.Create(now, 0, new OperationCanceledException(stopping.Token));
        await stopping.CancelAsync();

        // Act
        Func<Task> purge = () => fixture.RunBatch(stopping.Token).AsTask();
        await purge.ShouldThrow<OperationCanceledException>();

        // Assert
        fixture.AuditStore.PurgeRecords.ShouldBeEmpty();
    }
}
