using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using ViajantesTurismo.Admin.Infrastructure;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Schema;

/// <summary>An Admin database built from the migrations, with raw SQL access for schema-level checks.</summary>
internal sealed class AdminSchemaPostgreSqlScenario : IAsyncDisposable
{
    private readonly AdminWriteDbContext dbContext;
    private readonly NpgsqlDataSource dataSource;

    private AdminSchemaPostgreSqlScenario(AdminWriteDbContext dbContext, NpgsqlDataSource dataSource)
    {
        this.dbContext = dbContext;
        this.dataSource = dataSource;
    }

    /// <summary>Applies every Admin migration to a fixture-issued database.</summary>
    public static async Task<AdminSchemaPostgreSqlScenario> Create(string connectionString, CancellationToken ct)
    {
        var dbContext = new AdminWriteDbContextDesignTimeFactory().CreateDbContext([]);
        dbContext.Database.SetConnectionString(connectionString);
        await dbContext.Database.MigrateAsync(ct);
        return new AdminSchemaPostgreSqlScenario(dbContext, NpgsqlDataSource.Create(connectionString));
    }

    /// <summary>Runs <paramref name="sql" /> as one statement batch.</summary>
    public async Task Execute(string sql, CancellationToken ct)
    {
        await using var command = dataSource.CreateCommand(sql);
        _ = await command.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Records one disposition history entry that every history check accepts.</summary>
    public async Task RecordDispositionEntry(CancellationToken ct) => await Execute("""
        INSERT INTO disposition_history.entries ("Id", "Kind", "TargetId", "OccurredAt")
        VALUES ('0193f0c0-0000-7000-8000-000000000001', 'AuditRecordPurged', '0193f0c0-0000-7000-8000-000000000002', now());
        INSERT INTO disposition_history.watermarks ("Id", "CompleteThrough", "RecordedBy", "RecordedAt")
        VALUES ('0193f0c0-0000-7000-8000-000000000009', now(), 'actor-0001', now());
        """, ct);

    /// <summary>Reverts every Admin migration.</summary>
    public async Task RevertAllMigrations(CancellationToken ct) =>
        await dbContext.GetService<IMigrator>().MigrateAsync(Migration.InitialDatabase, ct);

    /// <summary>Lists the Admin migrations the database records as applied.</summary>
    public async Task<IReadOnlyList<string>> ReadAppliedMigrations(CancellationToken ct) =>
        [.. await dbContext.Database.GetAppliedMigrationsAsync(ct)];

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await dataSource.DisposeAsync();
        await dbContext.DisposeAsync();
    }
}
