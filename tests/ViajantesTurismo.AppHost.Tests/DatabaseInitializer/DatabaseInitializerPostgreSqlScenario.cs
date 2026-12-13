using Microsoft.EntityFrameworkCore;
using Npgsql;
using ViajantesTurismo.Branding.Infrastructure;

namespace ViajantesTurismo.AppHost.Tests.DatabaseInitializer;

/// <summary>Prepares and reads the Catalog database that the database initializer works on.</summary>
internal static class DatabaseInitializerPostgreSqlScenario
{
    /// <summary>Applies the Branding migrations, as a deployment does before it runs the database initializer.</summary>
    public static async Task MigrateBranding(string connectionString, CancellationToken ct)
    {
        await using var branding = new BrandingDbContextDesignTimeFactory().CreateDbContext([]);
        branding.Database.SetConnectionString(connectionString);
        await branding.Database.MigrateAsync(ct);
    }

    /// <summary>Counts the Branding revisions.</summary>
    public static async Task<long> CountBrandingRevisions(string connectionString, CancellationToken ct) =>
        await Count(connectionString, "SELECT count(*) FROM branding.\"BrandingSettingsRevisions\";", ct);

    /// <summary>Counts the tables of every application schema.</summary>
    public static async Task<long> CountTables(string connectionString, CancellationToken ct) =>
        await Count(
            connectionString,
            "SELECT count(*) FROM information_schema.tables WHERE table_schema NOT IN ('pg_catalog', 'information_schema');",
            ct);

    private static async Task<long> Count(string connectionString, string sql, CancellationToken ct)
    {
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using var command = dataSource.CreateCommand(sql);
        return await command.ExecuteScalarAsync(ct) is long count ? count : throw new InvalidOperationException("The query returned no count.");
    }
}
