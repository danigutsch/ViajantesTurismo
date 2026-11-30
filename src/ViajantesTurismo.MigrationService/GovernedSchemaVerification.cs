using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SharedKernel.EventSourcing.Npgsql;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Branding.Infrastructure;
using ViajantesTurismo.Catalog.Infrastructure;
using ViajantesTurismo.Management.Security;

namespace ViajantesTurismo.MigrationService;

/// <summary>Checks, without writing, that the governed executor brought every store to the state this release expects.</summary>
internal static class GovernedSchemaVerification
{
    private const string EventStore = "CatalogEventStore";

    /// <summary>
    /// Returns every store that is behind this release: an EF Core migration of this build that the migration history
    /// does not record, or a missing event-store table. A store ahead of this release passes, because expansion runs
    /// before the matching application rolls out. A context on a non-relational provider has no schema and passes.
    /// </summary>
    internal static async Task<IReadOnlyList<GovernedSchemaGap>> FindGaps(IServiceProvider serviceProvider, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);

        var gaps = new List<GovernedSchemaGap>();
        AddPending("AdminWriteDbContext", await serviceProvider.FindPendingAdminMigrations(ct), gaps);
        if (await AddPendingMigrations<CatalogDbContext>(serviceProvider, gaps, ct))
        {
            await AddMissingEventStoreTables(serviceProvider.GetRequiredService<NpgsqlDataSource>(), gaps, ct);
        }

        await AddPendingMigrations<BrandingDbContext>(serviceProvider, gaps, ct);
        await AddPendingMigrations<ManagementSecurityDbContext>(serviceProvider, gaps, ct);
        return gaps;
    }

    private static async Task<bool> AddPendingMigrations<TContext>(
        IServiceProvider serviceProvider, List<GovernedSchemaGap> gaps, CancellationToken ct)
        where TContext : DbContext
    {
        var context = serviceProvider.GetRequiredService<TContext>();
        if (!context.Database.IsRelational())
        {
            return false;
        }

        AddPending(typeof(TContext).Name, [.. await context.Database.GetPendingMigrationsAsync(ct)], gaps);
        return true;
    }

    private static void AddPending(string store, IReadOnlyList<string> pending, List<GovernedSchemaGap> gaps)
    {
        if (pending.Count > 0)
        {
            var count = pending.Count.ToString(CultureInfo.InvariantCulture);
            gaps.Add(new GovernedSchemaGap(store, $"{count} migration(s) not recorded, first {pending[0]}"));
        }
    }

    private static async Task AddMissingEventStoreTables(NpgsqlDataSource catalog, List<GovernedSchemaGap> gaps, CancellationToken ct)
    {
        await using var command = catalog.CreateCommand("""
            SELECT expected.name
            FROM (VALUES ('event_streams'), ('events'), ('projection_checkpoints')) AS expected(name)
            WHERE pg_catalog.to_regclass(pg_catalog.format('%I.%I', $1::text, expected.name)) IS NULL
            ORDER BY expected.name;
            """);
        command.Parameters.AddWithValue(new PostgreSqlEventSourcingOptions().Schema);
        var missing = new List<string>();
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
            {
                missing.Add(reader.GetString(0));
            }
        }

        if (missing.Count > 0)
        {
            gaps.Add(new GovernedSchemaGap(EventStore, "missing table(s) " + string.Join(", ", missing)));
        }
    }
}
