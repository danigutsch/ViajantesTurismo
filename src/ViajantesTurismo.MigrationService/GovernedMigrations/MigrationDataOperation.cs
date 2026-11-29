namespace ViajantesTurismo.MigrationService.GovernedMigrations;

/// <summary>Identifies a typed application action in a governed data step.</summary>
internal enum MigrationDataOperation
{
    /// <summary>Creates the initial Branding revision and its outbox publication when absent.</summary>
    BrandingRevisionBootstrap,
}
