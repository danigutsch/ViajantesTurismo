using Microsoft.EntityFrameworkCore;
using Npgsql;
using ViajantesTurismo.Catalog.Infrastructure;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Schema;

/// <summary>Builds Catalog databases from the migrations and describes their event store.</summary>
internal static class CatalogSchemaPostgreSqlScenario
{
    /// <summary>Applies every Catalog migration to a fixture-issued database.</summary>
    public static async Task Migrate(string connectionString, CancellationToken ct)
    {
        await using var dbContext = new CatalogDbContextDesignTimeFactory().CreateDbContext([]);
        dbContext.Database.SetConnectionString(connectionString);
        await dbContext.Database.MigrateAsync(ct);
    }

    /// <summary>
    /// Describes the tables, columns, constraints and indexes of the <c>event_sourcing</c> schema, one sorted line each,
    /// leaving out the indexes named in <paramref name="excludedIndexes" />.
    /// </summary>
    public static async Task<IReadOnlyList<string>> DescribeEventStore(
        string connectionString, IReadOnlyCollection<string> excludedIndexes, CancellationToken ct)
    {
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using var command = dataSource.CreateCommand("""
            SELECT 'column ' || c.table_name || '.' || c.column_name || ' ' || c.data_type
                || ' nullable=' || c.is_nullable || ' identity=' || c.is_identity
                || ' generation=' || COALESCE(c.identity_generation, '') || ' default=' || COALESCE(c.column_default, '')
            FROM information_schema.columns AS c
            WHERE c.table_schema = 'event_sourcing'
            UNION ALL
            SELECT 'constraint ' || r.relname || ' ' || pg_catalog.pg_get_constraintdef(k.oid)
            FROM pg_catalog.pg_constraint AS k
            JOIN pg_catalog.pg_class AS r ON r.oid = k.conrelid
            JOIN pg_catalog.pg_namespace AS n ON n.oid = r.relnamespace
            WHERE n.nspname = 'event_sourcing'
            UNION ALL
            SELECT 'index ' || i.tablename || ' ' || regexp_replace(i.indexdef, '^CREATE (UNIQUE )?INDEX \S+ ', 'CREATE \1INDEX ')
            FROM pg_catalog.pg_indexes AS i
            WHERE i.schemaname = 'event_sourcing' AND NOT (i.indexname = ANY(@excluded))
            ORDER BY 1
            """);
        command.Parameters.AddWithValue("excluded", excludedIndexes.ToArray());
        var lines = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            lines.Add(reader.GetString(0));
        }

        return lines;
    }
}
