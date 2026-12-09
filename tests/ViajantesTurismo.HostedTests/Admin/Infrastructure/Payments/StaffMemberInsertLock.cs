using Npgsql;

namespace ViajantesTurismo.HostedTests.Admin.Infrastructure.Payments;

/// <summary>Holds a lock that blocks staff member inserts, pausing a decision inside its save until committed.</summary>
internal sealed class StaffMemberInsertLock : IAsyncDisposable
{
    private readonly NpgsqlConnection _connection;
    private readonly NpgsqlTransaction _transaction;

    private StaffMemberInsertLock(NpgsqlConnection connection, NpgsqlTransaction transaction)
    {
        _connection = connection;
        _transaction = transaction;
    }

    /// <summary>Opens a control session that takes a share row exclusive lock on the staff member table.</summary>
    /// <param name="connectionString">The scenario database.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The held lock.</returns>
    public static async Task<StaffMemberInsertLock> Take(string connectionString, CancellationToken ct)
    {
        var connection = new NpgsqlConnection(connectionString);
        try
        {
            await connection.OpenAsync(ct);
            var transaction = await connection.BeginTransactionAsync(ct);
            await using var command = new NpgsqlCommand("LOCK TABLE staff.members IN SHARE ROW EXCLUSIVE MODE;", connection, transaction);
            await command.ExecuteNonQueryAsync(ct);
            return new StaffMemberInsertLock(connection, transaction);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    /// <summary>Releases the lock so paused decisions continue.</summary>
    /// <param name="ct">A token that can cancel the operation.</param>
    public async Task Commit(CancellationToken ct) => await _transaction.CommitAsync(ct);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _transaction.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
