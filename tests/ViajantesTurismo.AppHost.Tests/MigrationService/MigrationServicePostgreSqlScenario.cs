using Microsoft.EntityFrameworkCore;
using Npgsql;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Branding.Infrastructure;
using ViajantesTurismo.Catalog.Infrastructure;
using ViajantesTurismo.Management.Security;

namespace ViajantesTurismo.AppHost.Tests.MigrationService;

/// <summary>Reads what the migration service left in its three databases.</summary>
internal static class MigrationServicePostgreSqlScenario
{
    /// <summary>Lists, per context, whether the database records every migration of this build and nothing else.</summary>
    public static async Task<IReadOnlyDictionary<string, bool>> ReadMigrationState(
        MigrationServiceDatabases databases, CancellationToken ct)
    {
        await using var admin = new AdminWriteDbContextDesignTimeFactory().CreateDbContext([]);
        await using var catalog = new CatalogDbContextDesignTimeFactory().CreateDbContext([]);
        await using var branding = new BrandingDbContextDesignTimeFactory().CreateDbContext([]);
        await using var security = new ManagementSecurityDbContextFactory().CreateDbContext([]);
        (DbContext Context, string ConnectionString)[] contexts =
        [
            (admin, databases.Admin),
            (catalog, databases.Catalog),
            (branding, databases.Catalog),
            (security, databases.Security),
        ];
        var state = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var (context, connectionString) in contexts)
        {
            context.Database.SetConnectionString(connectionString);
            var applied = await context.Database.GetAppliedMigrationsAsync(ct);
            state[context.GetType().Name] = applied.SequenceEqual(context.Database.GetMigrations(), StringComparer.Ordinal);
        }

        return state;
    }

    /// <summary>Counts the Branding revisions and the Catalog event-store tables in the Catalog database.</summary>
    public static async Task<(long Revisions, long EventStoreTables)> ReadCatalogState(string connectionString, CancellationToken ct)
    {
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using var command = dataSource.CreateCommand("""
            SELECT (SELECT count(*) FROM branding."BrandingSettingsRevisions"),
                   (SELECT count(*) FROM information_schema.tables WHERE table_schema = 'event_sourcing');
            """);
        await using var reader = await command.ExecuteReaderAsync(ct);
        _ = await reader.ReadAsync(ct);
        return (reader.GetInt64(0), reader.GetInt64(1));
    }
}
