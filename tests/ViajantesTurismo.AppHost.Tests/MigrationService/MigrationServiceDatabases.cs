namespace ViajantesTurismo.AppHost.Tests.MigrationService;

/// <summary>The connection strings of the three databases the migration service prepares.</summary>
/// <param name="Admin">The Admin database.</param>
/// <param name="Catalog">The Catalog database, which also holds the Branding tables and the event store.</param>
/// <param name="Security">The Management security database.</param>
internal sealed record MigrationServiceDatabases(string Admin, string Catalog, string Security);
