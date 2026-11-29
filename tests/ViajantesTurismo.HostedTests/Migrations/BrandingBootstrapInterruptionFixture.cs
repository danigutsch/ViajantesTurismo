#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using ViajantesTurismo.Branding.Infrastructure;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Interrupts the reviewed Branding data write before its checkpoint commits.</summary>
internal static class BrandingBootstrapInterruptionFixture
{
    private const string Journal = "governed_migration_branding";
    private const string CatalogJournal = "governed_migration_catalog";
    private const string OutboxTable = "branding.outbox_messages";
    private const string CheckpointTable = "governed_migration_branding.batches";

    /// <summary>Applies the reviewed prerequisites and returns the exact Branding bootstrap steps.</summary>
    internal static async Task<MigrationExecutionTestStep[]> Prepare(MigrationExecutionPostgreSqlScenario scope, CancellationToken ct)
    {
        await scope.Provision(ct);
        await scope.ProvisionSharedBranding(ct);
        await scope.ProvisionCatalogEventStoreSchema(ct);
        await scope.GrantBaselineCreation(asBranding: false, ct);
        var catalog = await MigrationBaselineFixture.WriteManifest(scope, "catalog", ct, CatalogJournal);
        var catalogResult = await scope.Run(catalog, ct);
        catalogResult.Error.ShouldBe(string.Empty);
        catalogResult.ExitCode.ShouldBe(0);
        await scope.GrantWorkflowCorrelationExpansion(asBranding: false, ct);
        var catalogForward = await MigrationBaselineFixture.WriteForwardManifests(scope, "catalog", CatalogJournal, ct);
        foreach (var asset in catalogForward)
        {
            var expanded = await scope.Run(asset.Path, ct);
            expanded.Error.ShouldBe(string.Empty);
            expanded.ExitCode.ShouldBe(0);
        }

        await scope.GrantBaselineCreation(asBranding: true, ct);
        var branding = await MigrationBaselineFixture.WriteManifest(scope, "branding", ct, Journal);
        var brandingResult = await scope.Run(branding, ct, asBranding: true);
        brandingResult.Error.ShouldBe(string.Empty);
        brandingResult.ExitCode.ShouldBe(0);
        await scope.GrantWorkflowCorrelationExpansion(asBranding: true, ct);
        var expansion = await MigrationBaselineFixture.WriteWorkflowCorrelationManifest(scope, "branding", ct, Journal);
        var expandedBranding = await scope.Run(expansion, ct, asBranding: true);
        expandedBranding.Error.ShouldBe(string.Empty);
        expandedBranding.ExitCode.ShouldBe(0);
        await scope.GrantBrandingBootstrap(ct);

        var ready = await MigrationBaselineFixture.ReadScript("branding-bootstrap-ready", ct);
        var verify = await MigrationBaselineFixture.ReadScript("branding-bootstrap-verify", ct);
        return
        [
            new("data", ready, "batched", VerifySql: verify, Operation: "brandingRevisionBootstrap"),
            new("verify", verify),
        ];
    }

    /// <summary>Disconnects the same leased data session after its real store writes and before the checkpoint commits.</summary>
    internal static async Task<(int ExitCode, string Error)> Interrupt(
        MigrationExecutionPostgreSqlScenario scope, string manifest, CancellationToken ct)
    {
        await using var outboxBlocker = await scope.OpenControl(ct);
        await using var outboxFence = await outboxBlocker.BeginTransactionAsync(ct);
        await using var outboxLock = new NpgsqlCommand(
            "LOCK TABLE branding.outbox_messages IN SHARE MODE;", outboxBlocker, outboxFence) { CommandTimeout = 5 };
        await outboxLock.ExecuteNonQueryAsync(ct);
        await using var checkpointBlocker = await scope.OpenControl(ct);
        await using var checkpointFence = await checkpointBlocker.BeginTransactionAsync(ct);
        await using var data = await scope.OpenMigrationData(asBranding: true, ct);
        var dataLogin = data.UserName.ShouldNotBeNull();
        await data.CloseAsync();
        using var child = CancellationTokenSource.CreateLinkedTokenSource(ct);
        child.CancelAfter(TimeSpan.FromSeconds(40));
        var execution = scope.Run(manifest, child.Token, asBranding: true);
        try
        {
            var dataProcess = await WaitForWrite(scope, dataLogin, outboxBlocker.ProcessID, OutboxTable, 0, execution, ct);
            // The journal table exists once the CLI has dispatched the application data operation.
            await using var checkpointLock = new NpgsqlCommand(
                "LOCK TABLE governed_migration_branding.batches IN SHARE MODE;", checkpointBlocker, checkpointFence) { CommandTimeout = 5 };
            await checkpointLock.ExecuteNonQueryAsync(ct);
            await outboxFence.RollbackAsync(ct);
            _ = await WaitForWrite(scope, dataLogin, checkpointBlocker.ProcessID, CheckpointTable, dataProcess, execution, ct);
            var interrupted = await execution;
            return (interrupted.ExitCode, interrupted.Error);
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
                    // The scoped child has stopped before the fixture leaves its database lease.
                }
            }
        }
    }

    /// <summary>Reads the current revision through the production Branding store using the read-only fixture verifier.</summary>
    internal static async Task<BrandingSettingsSnapshot?> ReadCurrent(MigrationExecutionPostgreSqlScenario scope, CancellationToken ct)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Development });
        builder.Logging.ClearProviders();
        builder.Configuration[$"ConnectionStrings:{ResourceNames.CatalogDatabase}"] = scope.BrandingVerifierConnectionString;
        builder.Services.AddSingleton(TimeProvider.System);
        builder.AddBrandingInfrastructure(addOutboxRelay: false);
        await using var services = builder.Services.BuildServiceProvider();
        await using var reader = services.CreateAsyncScope();
        return await reader.ServiceProvider.GetRequiredService<IBrandingSettingsRevisionStore>().GetCurrent(ct);
    }

    private static async Task<int> WaitForWrite(
        MigrationExecutionPostgreSqlScenario scope, string login, int blocker, string relation, int dataProcess,
        Task<(int ExitCode, string Output, string Error)> execution, CancellationToken ct)
    {
        // The migration process starts cold and shares the server with the rest of the suite, so the wait stays
        // just below the process budget instead of assuming a fast start.
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(50));
        try
        {
            return await PollForWrite(scope, login, blocker, relation, dataProcess, timer, deadline.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            var state = "The migration process was still running.";
            if (execution.IsCompletedSuccessfully)
            {
                var ended = await execution;
                state = $"The migration process had already ended with status {ended.ExitCode}: {ended.Error.Trim()}";
            }

            throw new InvalidOperationException($"The Branding data session did not reach the write on {relation}. {state}");
        }
    }

    private static async Task<int> PollForWrite(
        MigrationExecutionPostgreSqlScenario scope, string login, int blocker, string relation, int dataProcess,
        PeriodicTimer timer, CancellationToken deadline)
    {
        do
        {
            var command = new NpgsqlCommand("""
                SELECT COALESCE((
                    SELECT CASE
                        WHEN $4 = 0 THEN waiter.pid
                        WHEN pg_catalog.pg_terminate_backend(waiter.pid, 5000) THEN waiter.pid
                    END
                    FROM pg_catalog.pg_locks AS waiter
                    JOIN pg_catalog.pg_stat_activity AS activity ON activity.pid = waiter.pid
                    WHERE activity.datname = current_database() AND activity.usename = $1
                      AND waiter.locktype = 'relation' AND waiter.mode = 'RowExclusiveLock' AND NOT waiter.granted
                      AND waiter.relation = pg_catalog.to_regclass($3)
                      AND $2 = ANY (pg_catalog.pg_blocking_pids(waiter.pid))
                      AND ($4 = 0 OR (
                          waiter.pid = $4 AND EXISTS (
                              SELECT 1 FROM pg_catalog.pg_locks AS prior_lock
                              WHERE prior_lock.pid = waiter.pid AND prior_lock.database = waiter.database
                                AND prior_lock.granted AND prior_lock.mode = 'RowExclusiveLock'
                                AND prior_lock.relation = 'branding.outbox_messages'::regclass)
                      ))
                ), 0);
                """);
            command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = login });
            command.Parameters.Add(new NpgsqlParameter<int> { TypedValue = blocker });
            command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = relation });
            command.Parameters.Add(new NpgsqlParameter<int> { TypedValue = dataProcess });
            var process = await scope.Read<int>(command, deadline);
            if (process != 0)
            {
                return process;
            }
        } while (await timer.WaitForNextTickAsync(deadline));

        throw new OperationCanceledException(deadline);
    }
}
