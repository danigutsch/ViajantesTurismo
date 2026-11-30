namespace ViajantesTurismo.MigrationService;

/// <summary>Selects who changes the application database schemas when the initializer runs.</summary>
internal sealed class SchemaChangeOptions
{
    /// <summary>The configuration section these options bind from.</summary>
    public const string SectionName = "SchemaChanges";

    /// <summary>
    /// The owner of schema changes. Unset, it is <see cref="SchemaChangeOwner.RuntimeMigrations"/> in Development and
    /// <see cref="SchemaChangeOwner.GovernedExecutor"/> in every other environment.
    /// </summary>
    public SchemaChangeOwner Owner
    {
        get; set;
    }
}
