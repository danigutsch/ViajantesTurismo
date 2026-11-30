namespace ViajantesTurismo.MigrationService;

/// <summary>Describes one store that is not at the state this release expects.</summary>
/// <param name="Store">The context or provider that owns the missing schema objects.</param>
/// <param name="Detail">What is missing, using only migration and table identifiers.</param>
internal sealed record GovernedSchemaGap(string Store, string Detail);
