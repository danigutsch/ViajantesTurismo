#nullable enable

using Npgsql;
using SharedKernel.Npgsql.Testing;
using ViajantesTurismo.Resources;
using PostgreSqlTestServerFixture = ViajantesTurismo.HostedTests.Infrastructure.PostgreSqlTestServerFixture;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Owns the three application databases one initializer run connects to.</summary>
internal sealed class MigrationSchemaOwnershipScenario(
    PostgreSqlTestDatabaseLease admin, PostgreSqlTestDatabaseLease catalog, PostgreSqlTestDatabaseLease security) : IAsyncDisposable
{
    /// <summary>The failure type the initializer reports when a database is not at the governed state.</summary>
    internal const string NotAtGovernedState = "ViajantesTurismo.MigrationService.GovernedSchemaStateException";

    /// <summary>The configured owner that lets the initializer apply schema changes itself.</summary>
    internal const string RuntimeOwner = "RuntimeMigrations";

    /// <summary>Leases empty Admin, Catalog and Management Security databases.</summary>
    public static async Task<MigrationSchemaOwnershipScenario> Create(PostgreSqlTestServerFixture fixture, CancellationToken ct) =>
        new(await fixture.CreateDatabase(ct), await fixture.CreateDatabase(ct), await fixture.CreateDatabase(ct));

    /// <summary>Runs the initializer outside Development, with the schema owner configured or left to its default.</summary>
    public Task<(int ExitCode, string Output, string Error)> RunOutsideDevelopment(string? owner, CancellationToken ct)
    {
        const string ownerVariable = "SchemaChanges__Owner";
        var environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["DOTNET_ENVIRONMENT"] = "Production",
            [$"ConnectionStrings__{ResourceNames.AdminDatabase}"] = admin.ConnectionString,
            [$"ConnectionStrings__{ResourceNames.CatalogDatabase}"] = catalog.ConnectionString,
            [$"ConnectionStrings__{ResourceNames.SecurityDatabase}"] = security.ConnectionString,
        };
        if (owner is not null)
        {
            environment[ownerVariable] = owner;
        }

        return MigrationExecutionPostgreSqlScenario.RunInitializer(environment, [ownerVariable], ct);
    }

    /// <summary>Counts the schemas and relations outside the PostgreSQL system schemas in all three databases.</summary>
    public async Task<long> CountApplicationObjects(CancellationToken ct)
    {
        const string query = """
            SELECT (SELECT count(*) FROM pg_catalog.pg_namespace
                    WHERE nspname !~ '^pg_' AND nspname <> 'information_schema')
                 + (SELECT count(*) FROM pg_catalog.pg_class AS relation
                    JOIN pg_catalog.pg_namespace AS schema ON schema.oid = relation.relnamespace
                    WHERE schema.nspname !~ '^pg_' AND schema.nspname <> 'information_schema');
            """;
        long total = 0;
        foreach (var database in new[] { admin, catalog, security })
        {
            await using var connection = new NpgsqlConnection(database.ConnectionString);
            await connection.OpenAsync(ct);
            await using var command = new NpgsqlCommand(query, connection);
            total += (long)(await command.ExecuteScalarAsync(ct) ?? 0L);
        }

        return total;
    }

    /// <summary>Removes the newest Admin migration from the history, as if the governed expansion had not run.</summary>
    public Task ForgetNewestAdminMigration(CancellationToken ct) => Execute(admin, new NpgsqlCommand("""
        DELETE FROM public."__EFMigrationsHistory"
        WHERE "MigrationId" = (SELECT max("MigrationId") FROM public."__EFMigrationsHistory");
        """), ct);

    /// <summary>Removes one provider table of the Catalog event store.</summary>
    public Task DropEventStoreCheckpoints(CancellationToken ct) =>
        Execute(catalog, new NpgsqlCommand("DROP TABLE event_sourcing.projection_checkpoints;"), ct);

    private static async Task Execute(PostgreSqlTestDatabaseLease database, NpgsqlCommand statement, CancellationToken ct)
    {
        await using var command = statement;
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync(ct);
        command.Connection = connection;
        await command.ExecuteNonQueryAsync(ct);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await admin.DisposeAsync();
        await catalog.DisposeAsync();
        await security.DisposeAsync();
    }
}
