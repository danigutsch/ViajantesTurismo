using Npgsql;
using SharedKernel.Npgsql;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Infrastructure.Documents;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

/// <summary>
/// Owns a durable maintenance host whose draft drain has started and waits for a lock on the revisions table, while the audit
/// and idempotency schedules are registered but not due, so a takeover can only be handed the draft run.
/// </summary>
internal sealed class BlockedDraftDrainScenario : IAsyncDisposable
{
    private readonly NpgsqlConnection blocker;
    private readonly NpgsqlCommand holdDrafts;
    private readonly DurableDocumentMaintenanceTestHost host;

    private BlockedDraftDrainScenario(
        NpgsqlDataSource pool,
        PostgreSqlJobScheduler scheduler,
        NpgsqlConnection blocker,
        NpgsqlTransaction held,
        NpgsqlCommand holdDrafts,
        DurableDocumentMaintenanceTestHost host,
        PostgreSqlScheduleRun original)
    {
        Pool = pool;
        Scheduler = scheduler;
        this.blocker = blocker;
        Held = held;
        this.holdDrafts = holdDrafts;
        this.host = host;
        Original = original;
    }

    /// <summary>Gets the connection pool over the database, owned by this scenario.</summary>
    public NpgsqlDataSource Pool
    {
        get;
    }

    /// <summary>Gets the scheduler over the maintenance schema.</summary>
    public PostgreSqlJobScheduler Scheduler
    {
        get;
    }

    /// <summary>Gets the open transaction that holds the lock on the revisions table until it is rolled back.</summary>
    public NpgsqlTransaction Held
    {
        get;
    }

    /// <summary>Gets the draft run that the blocked drain started.</summary>
    public PostgreSqlScheduleRun Original
    {
        get;
    }

    /// <summary>Locks the revisions table of the database, starts a durable maintenance host and waits until its draft drain is blocked on the lock.</summary>
    public static async Task<BlockedDraftDrainScenario> Start(PostgreSqlDocumentStoreScenario database, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(database);

        var pool = database.CreateMaintenanceDataSource();
        NpgsqlConnection? blocker = null;
        NpgsqlTransaction? held = null;
        NpgsqlCommand? holdDrafts = null;
        DurableDocumentMaintenanceTestHost? host = null;
        try
        {
            var scheduler = new PostgreSqlJobScheduler(pool, "document_maintenance");
            // WHY: only the draft job may be due, otherwise a takeover can be handed another job's run, or none.
            var auditRegistered = await scheduler.Register(DocumentMaintenanceSchedule.GetJobName(DocumentMaintenanceJob.Audit), null, null, ct);
            var idempotencyRegistered = await scheduler.Register(DocumentMaintenanceSchedule.GetJobName(DocumentMaintenanceJob.Idempotency), null, null, ct);
            if (!auditRegistered || !idempotencyRegistered)
            {
                throw new InvalidOperationException("The audit and idempotency schedules were not registered.");
            }

            blocker = await pool.OpenConnectionAsync(ct);
            held = await blocker.BeginTransactionAsync(ct);
            holdDrafts = new NpgsqlCommand("""LOCK TABLE document_workflow.revisions IN ACCESS EXCLUSIVE MODE""", blocker, held);
            _ = await holdDrafts.ExecuteNonQueryAsync(ct);
            host = database.CreateDurableMaintenanceHost();
            await host.Start(ct);
            var original = await PostgreSqlDocumentStoreScenario.WaitForMaintenanceRun(
                scheduler, DocumentMaintenanceJob.Drafts, PostgreSqlScheduleRunStatus.Running, ct);
            await database.WaitForBlockedSession(ct);
            return new BlockedDraftDrainScenario(pool, scheduler, blocker, held, holdDrafts, host, original);
        }
        catch
        {
            if (host is not null)
            {
                await host.DisposeAsync();
            }

            if (holdDrafts is not null)
            {
                await holdDrafts.DisposeAsync();
            }

            if (held is not null)
            {
                await held.DisposeAsync();
            }

            if (blocker is not null)
            {
                await blocker.DisposeAsync();
            }

            await pool.DisposeAsync();
            throw;
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await host.DisposeAsync();
        await holdDrafts.DisposeAsync();
        await Held.DisposeAsync();
        await blocker.DisposeAsync();
        await Pool.DisposeAsync();
    }
}
