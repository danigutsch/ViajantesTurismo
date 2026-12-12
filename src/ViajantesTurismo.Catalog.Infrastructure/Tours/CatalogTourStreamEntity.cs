namespace ViajantesTurismo.Catalog.Infrastructure.Tours;

/// <summary>
/// The committed state of one tour event stream that PostgreSQL rules depend on. A trigger writes it in the transaction
/// that appends the event.
/// </summary>
internal sealed class CatalogTourStreamEntity
{
    /// <summary>The table of committed tour stream state.</summary>
    internal const string TableName = "CatalogTourStreams";

    /// <summary>The event stream of the tour.</summary>
    public required string StreamId
    {
        get; init;
    }

    /// <summary>The public address that the last committed event gave the tour. No other tour can have it.</summary>
    public required string Slug
    {
        get; init;
    }
}
