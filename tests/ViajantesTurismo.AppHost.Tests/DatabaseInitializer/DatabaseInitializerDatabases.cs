namespace ViajantesTurismo.AppHost.Tests.DatabaseInitializer;

/// <summary>The connection strings of the two databases the database initializer writes to.</summary>
/// <param name="Admin">The Admin database.</param>
/// <param name="Catalog">The Catalog database, which also holds the Branding tables.</param>
internal sealed record DatabaseInitializerDatabases(string Admin, string Catalog);
