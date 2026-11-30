using Npgsql;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Controls the in-transaction interruption of the exact Catalog workflow expansion.</summary>
internal static class CatalogWorkflowInterruptionFixture
{
    /// <summary>Blocks the second ALTER and disconnects only the owner performing the two approved ALTERs.</summary>
    internal static async Task<int> InterruptExpansion(
        MigrationExecutionPostgreSqlScenario scope, string owner, string manifest, CancellationToken ct)
    {
        await using var blocker = await scope.OpenControl(ct);
        await using var held = await blocker.BeginTransactionAsync(ct);
        await using var hold = new NpgsqlCommand("LOCK TABLE messaging.outbox_messages IN ACCESS SHARE MODE;", blocker, held);
        await hold.ExecuteNonQueryAsync(ct);
        using var child = CancellationTokenSource.CreateLinkedTokenSource(ct);
        child.CancelAfter(TimeSpan.FromSeconds(40));
        var execution = scope.Run(manifest, child.Token);
        try
        {
            await DisconnectWaiter(scope, owner, blocker.ProcessID, ct);
            var stopped = await execution;
            return stopped.ExitCode;
        }
        finally
        {
            if (!execution.IsCompleted)
            {
                await child.CancelAsync();
                try
                {
                    await execution;
                }
                catch (OperationCanceledException) when (child.IsCancellationRequested)
                {
                    // The scoped migration process is stopped before releasing the held table lock.
                }
            }
        }
    }

    /// <summary>Reads the physical workflow shape, its EF entry, and the previously applied causation column.</summary>
    internal static async Task<(long Columns, long Indexes, bool History, bool Causation)> ReadSchema(
        MigrationExecutionPostgreSqlScenario scope, CancellationToken ct)
    {
        await using var connection = await scope.OpenControl(ct);
        await using var command = new NpgsqlCommand("""
            SELECT (SELECT count(*) FROM pg_catalog.pg_attribute
                    WHERE attrelid IN ('messaging.transport_messages'::regclass, 'messaging.outbox_messages'::regclass)
                      AND attname = 'WorkflowCorrelationId' AND attnum > 0 AND NOT attisdropped),
                   (SELECT count(*) FROM pg_catalog.pg_indexes WHERE schemaname = 'messaging'
                    AND indexname IN ('IX_transport_messages_ConsumerName_WorkflowCorrelationId_Recei~',
                                      'IX_outbox_messages_WorkflowCorrelationId_EnqueuedAt_Id')),
                   EXISTS (SELECT 1 FROM public."__EFMigrationsHistory"
                           WHERE "MigrationId" = '20261126125355_AddCatalogWorkflowCorrelation'),
                   EXISTS (SELECT 1 FROM pg_catalog.pg_attribute WHERE attrelid = 'event_sourcing.events'::regclass
                           AND attname = 'causation_event_id' AND attnum > 0 AND NOT attisdropped);
            """, connection);
        await using var result = await command.ExecuteReaderAsync(ct);
        if (!await result.ReadAsync(ct))
        {
            throw new InvalidOperationException("The Catalog workflow schema inspection returned no state.");
        }

        return (result.GetInt64(0), result.GetInt64(1), result.GetBoolean(2), result.GetBoolean(3));
    }

    /// <summary>Reads the durable attempt sequence for this exact Catalog migration.</summary>
    internal static Task<string> ReadJournal(MigrationExecutionPostgreSqlScenario scope, CancellationToken ct) =>
        scope.Read<string>(new NpgsqlCommand("""
            SELECT COALESCE(string_agg(phase || ':' || state || COALESCE(':' || failure_code, ''), ',' ORDER BY attempt_id), '')
            FROM governed_migration_catalog.attempts
            WHERE context = 'catalog' AND migration_id = 'catalog-workflow-correlation';
            """), ct);

    private static async Task DisconnectWaiter(
        MigrationExecutionPostgreSqlScenario scope, string owner, int blocker, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(20));
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(50));
        do
        {
            var command = new NpgsqlCommand("""
                SELECT COALESCE((
                    SELECT pg_catalog.pg_terminate_backend(waiter.pid, 5000)
                    FROM pg_catalog.pg_locks AS waiter
                    JOIN pg_catalog.pg_stat_activity AS activity ON activity.pid = waiter.pid
                    WHERE activity.datname = current_database() AND activity.usename = $1
                      AND waiter.locktype = 'relation' AND waiter.mode = 'AccessExclusiveLock' AND NOT waiter.granted
                      AND waiter.relation = 'messaging.outbox_messages'::regclass
                      AND $2 = ANY (pg_catalog.pg_blocking_pids(waiter.pid))
                      AND EXISTS (
                          SELECT 1 FROM pg_catalog.pg_locks AS prior_lock
                          WHERE prior_lock.pid = waiter.pid AND prior_lock.database = waiter.database AND prior_lock.granted
                            AND prior_lock.locktype = 'relation' AND prior_lock.mode = 'AccessExclusiveLock'
                            AND prior_lock.relation = 'messaging.transport_messages'::regclass)
                    ), false);
                """);
            command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = owner });
            command.Parameters.Add(new NpgsqlParameter<int> { TypedValue = blocker });
            if (await scope.Read<bool>(command, deadline.Token))
            {
                return;
            }
        } while (await timer.WaitForNextTickAsync(deadline.Token));

        throw new InvalidOperationException("The Catalog migration owner did not reach the second reviewed ALTER.");
    }
}
