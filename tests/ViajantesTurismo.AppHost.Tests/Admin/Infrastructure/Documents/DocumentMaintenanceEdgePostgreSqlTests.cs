using Npgsql;
using SharedKernel.IntegrationTesting;
using SharedKernel.Npgsql;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents.Maintenance;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Infrastructure.Documents;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

/// <summary>Verifies document maintenance at its transaction, lease, and history-entry boundaries on PostgreSQL.</summary>
[Trait(TestTraitNames.CategoryName, IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class DocumentMaintenanceEdgePostgreSqlTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task A_schedule_control_applied_outside_the_admin_transaction_is_refused_without_changing_the_schedule()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await scenario.MigrateTo(null, ct);
        await scenario.RegisterMaintenanceSchedule(DocumentMaintenanceJob.Drafts, ct);
        var pause = new ControlDocumentMaintenanceCommand(DocumentMaintenanceJob.Drafts, DocumentMaintenanceControlAction.Pause,
            new CreateDocumentMaintenanceControlDto
            {
                RequestId = Guid.CreateVersion7(),
                Confirmed = true,
                Reason = "Synthetic operator pause."
            },
            "test-scheduler-actor");

        // Act
        Func<Task> apply = () => scenario.ApplyMaintenanceControlToStore(pause, withinTransaction: false, ct);

        // Assert
        var refusal = await apply.ShouldThrow<InvalidOperationException>();
        refusal.Message.ShouldBe("Schedule controls require the Admin PostgreSQL transaction.");
        var (schedule, audit) = await scenario.ReadMaintenanceControl(DocumentMaintenanceJob.Drafts, ct);
        schedule.IsPaused.ShouldBeFalse();
        audit.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_schedule_control_with_an_action_outside_the_known_set_is_refused_and_leaves_no_audit()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await scenario.MigrateTo(null, ct);
        await scenario.RegisterMaintenanceSchedule(DocumentMaintenanceJob.Drafts, ct);
        var unknown = new ControlDocumentMaintenanceCommand(DocumentMaintenanceJob.Drafts, (DocumentMaintenanceControlAction)999,
            new CreateDocumentMaintenanceControlDto
            {
                RequestId = Guid.CreateVersion7(),
                Confirmed = true,
                Reason = "Synthetic unknown control."
            },
            "test-scheduler-actor");

        // Act
        Func<Task> apply = () => scenario.ApplyMaintenanceControlToStore(unknown, withinTransaction: true, ct);

        // Assert
        var refusal = await apply.ShouldThrow<InvalidOperationException>();
        refusal.Message.ShouldBe("The maintenance action is unsupported.");
        var (schedule, audit) = await scenario.ReadMaintenanceControl(DocumentMaintenanceJob.Drafts, ct);
        schedule.IsPaused.ShouldBeFalse();
        audit.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_worker_that_finishes_its_batch_after_losing_the_lease_leaves_the_run_to_the_new_owner()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var job = DocumentMaintenanceJob.Drafts;
        var jobName = DocumentMaintenanceSchedule.GetJobName(job);
        var expired = DocumentInfrastructureTestData.CreateDocument(
            TimeProvider.System.GetUtcNow().AddDays(-DocumentLimits.DraftRetentionDays - 1));
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await scenario.Seed(expired);
        await using var pool = scenario.CreateMaintenanceDataSource();
        var scheduler = new PostgreSqlJobScheduler(pool, "document_maintenance");
        // Only the draft job may be due: otherwise the takeover below can be handed another job's run, or none.
        var auditRegistered = await scheduler.Register(DocumentMaintenanceSchedule.GetJobName(DocumentMaintenanceJob.Audit), null, null, ct);
        var idempotencyRegistered = await scheduler.Register(DocumentMaintenanceSchedule.GetJobName(DocumentMaintenanceJob.Idempotency), null, null, ct);
        auditRegistered.ShouldBeTrue();
        idempotencyRegistered.ShouldBeTrue();
        await using var blocker = await pool.OpenConnectionAsync(ct);
        await using var held = await blocker.BeginTransactionAsync(ct);
        await using var holdDrafts = new NpgsqlCommand("""LOCK TABLE document_workflow.revisions IN ACCESS EXCLUSIVE MODE""", blocker, held);
        _ = await holdDrafts.ExecuteNonQueryAsync(ct);
        await using var host = scenario.CreateDurableMaintenanceHost();
        await host.Start(ct);
        var original = await PostgreSqlDocumentStoreScenario.WaitForMaintenanceRun(scheduler, job, PostgreSqlScheduleRunStatus.Running, ct);
        await scenario.WaitForBlockedSession(ct);

        // Act
        var expiredLeases = await PostgreSqlDocumentStoreScenario.ExpireMaintenanceLease(pool, original.RunId, ct);
        var replacement = await scheduler.Acquire(TimeSpan.FromMinutes(2), ct);
        await held.RollbackAsync(ct);
        await scenario.WaitForUnblockedSessions(ct);
        var purged = await Eventually.Until(
            async ct => (await scenario.GetRevisions(ct)).Length == 0 ? "purged" : null, TimeSpan.FromSeconds(30), ct);
        var current = await scheduler.ReadActive(jobName, null, 1, ct);
        var finalized = await scheduler.Complete(replacement.ShouldNotBeNull(), PostgreSqlScheduleRunStatus.Succeeded, null, ct);

        // Assert
        expiredLeases.ShouldBe(1);
        purged.ShouldBe("purged");
        replacement.RunId.ShouldBe(original.RunId);
        var active = current.Runs.ShouldHaveSingleItem();
        active.RunId.ShouldBe(replacement.RunId);
        active.FinishedAt.ShouldBeNull();
        finalized.ShouldBeTrue();
    }

    [Fact]
    public async Task Audit_removal_history_names_the_lineage_of_each_record_and_none_for_an_unowned_record()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var lineage = Guid.CreateVersion7();

        // Act
        var lineages = scenario.StageAuditPurgeHistory(
        [
            (Guid.CreateVersion7(), lineage),
            (Guid.CreateVersion7(), DocumentAuditLineage.NoLineage),
            (Guid.CreateVersion7(), null),
        ]);

        // Assert
        lineages.Count(stamped => stamped == lineage).ShouldBe(1);
        lineages.Count(stamped => stamped is null).ShouldBe(2);
    }

    [Fact]
    public async Task Staging_removal_history_fails_loudly_when_a_removed_record_cannot_form_its_entry()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var lineage = Guid.CreateVersion7();
        (Guid RecordId, Guid? LineageId)[] owned = [(Guid.CreateVersion7(), lineage), (Guid.CreateVersion7(), lineage)];
        (Guid RecordId, Guid? LineageId)[] unnamedRecord = [(Guid.Empty, lineage)];
        (string Scope, string Key, Guid? LineageId)[] purgedEntries = [("documents.generate", "synthetic-key-1", lineage)];
        (string Scope, string Key, Guid? LineageId)[] unnamedEntries = [(" ", "synthetic-key-2", lineage)];

        // Act
        var staged = scenario.StageAuditPurgeHistory(owned);
        var stagedPurges = scenario.StageIdempotencyPurgeHistory(purgedEntries);
        Action stageUnnamedRecord = () => scenario.StageAuditPurgeHistory(unnamedRecord);
        Action stageUnnamed = () => scenario.StageIdempotencyPurgeHistory(unnamedEntries);

        // Assert
        staged.Length.ShouldBe(2);
        stagedPurges.ShouldBe(1);
        var recordFailure = stageUnnamedRecord.ShouldThrow<InvalidOperationException>();
        recordFailure.Message.ShouldBe("A removed document record could not form its disposition history entry.");
        var unnamedFailure = stageUnnamed.ShouldThrow<InvalidOperationException>();
        unnamedFailure.Message.ShouldBe("A removed document record could not form its disposition history entry.");
    }
}
