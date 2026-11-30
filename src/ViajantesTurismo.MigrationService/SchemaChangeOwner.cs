namespace ViajantesTurismo.MigrationService;

/// <summary>Names who may change the application database schemas.</summary>
internal enum SchemaChangeOwner
{
    /// <summary>
    /// Only the governed executor changes schemas. The initializer checks, read-only, that every database is at the
    /// state this release expects and fails when one is not.
    /// </summary>
    GovernedExecutor,

    /// <summary>The initializer applies the EF Core migrations and initializes the event store itself.</summary>
    RuntimeMigrations,
}
