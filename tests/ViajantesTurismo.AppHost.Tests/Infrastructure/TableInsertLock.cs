using Npgsql;

namespace ViajantesTurismo.AppHost.Tests.Infrastructure;

/// <summary>Holds a lock that blocks inserts into tables, pausing concurrent commands inside their save until committed.</summary>
internal sealed class TableInsertLock : IAsyncDisposable
{
    private static readonly TimeSpan WaitBudget = TimeSpan.FromSeconds(20);

    private readonly string _connectionString;
    private readonly NpgsqlConnection _connection;
    private readonly NpgsqlTransaction _transaction;

    private TableInsertLock(string connectionString, NpgsqlConnection connection, NpgsqlTransaction transaction)
    {
        _connectionString = connectionString;
        _connection = connection;
        _transaction = transaction;
    }

    /// <summary>Opens a control session that takes a share row exclusive lock on the tables.</summary>
    /// <param name="connectionString">The scenario database.</param>
    /// <param name="tables">The quoted table names, separated by commas.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The held lock.</returns>
    public static async Task<TableInsertLock> Take(string connectionString, string tables, CancellationToken ct)
    {
        var connection = new NpgsqlConnection(connectionString);
        try
        {
            await connection.OpenAsync(ct);
            var transaction = await connection.BeginTransactionAsync(ct);
            await using var select = new NpgsqlCommand("SELECT pg_catalog.set_config('test.locked_tables', @tables, true);", connection, transaction);
            _ = select.Parameters.AddWithValue("tables", tables);
            _ = await select.ExecuteNonQueryAsync(ct);
            await using var command = new NpgsqlCommand("""
                DO $$ BEGIN
                    EXECUTE 'LOCK TABLE ' || pg_catalog.current_setting('test.locked_tables') || ' IN SHARE ROW EXCLUSIVE MODE';
                END $$;
                """, connection, transaction);
            _ = await command.ExecuteNonQueryAsync(ct);
            return new TableInsertLock(connectionString, connection, transaction);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    /// <summary>Waits until at least <paramref name="count" /> sessions of the scenario database wait on a lock.</summary>
    public async Task WaitForWaiters(int count, CancellationToken ct)
    {
        await using var dataSource = NpgsqlDataSource.Create(_connectionString);
        await using var command = dataSource.CreateCommand("""
            SELECT count(*) FROM pg_catalog.pg_stat_activity
            WHERE datname = pg_catalog.current_database() AND wait_event_type = 'Lock'
            """);
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(WaitBudget);
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(25));
        while ((long)(await command.ExecuteScalarAsync(budget.Token) ?? 0L) < count)
        {
            _ = await timer.WaitForNextTickAsync(budget.Token);
        }
    }

    /// <summary>Releases the lock so the paused commands continue.</summary>
    /// <param name="ct">A token that can cancel the operation.</param>
    public async Task Commit(CancellationToken ct) => await _transaction.CommitAsync(ct);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _transaction.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
