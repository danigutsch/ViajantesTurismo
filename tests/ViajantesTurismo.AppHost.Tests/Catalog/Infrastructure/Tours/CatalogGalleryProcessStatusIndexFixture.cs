using Npgsql;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Tours;

/// <summary>Inspects the Gallery status indexes in the isolated Catalog test database.</summary>
internal static class CatalogGalleryProcessStatusIndexFixture
{
    /// <summary>The index that locates a committed Gallery outcome by stream and intent identity.</summary>
    internal const string OutcomeIndexName = "ix_catalog_events_gallery_intent_outcome";

    /// <summary>The index that locates a committed tour retirement by stream.</summary>
    internal const string RetirementIndexName = "ix_catalog_events_tour_retirement";

    /// <summary>Gets the names of both Gallery status indexes.</summary>
    internal static IReadOnlyList<string> IndexNames => [OutcomeIndexName, RetirementIndexName];

    /// <summary>Counts the valid Gallery indexes in the event store schema.</summary>
    internal static async Task<int> CountValidIndexes(NpgsqlDataSource dataSource, CancellationToken ct)
    {
        await using var command = dataSource.CreateCommand("""
            SELECT count(*)::integer
            FROM pg_catalog.pg_index AS index_definition
            JOIN pg_catalog.pg_class AS relation ON relation.oid = index_definition.indexrelid
            JOIN pg_catalog.pg_namespace AS schema ON schema.oid = relation.relnamespace
            WHERE schema.nspname = 'event_sourcing'
              AND relation.relname IN (@outcome, @retirement)
              AND index_definition.indisvalid AND index_definition.indisready
            """);
        command.Parameters.AddWithValue("outcome", OutcomeIndexName);
        command.Parameters.AddWithValue("retirement", RetirementIndexName);
        return (int)(await command.ExecuteScalarAsync(ct) ?? throw new InvalidDataException("The index count is unavailable."));
    }
}
