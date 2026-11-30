using System.Text.Json.Serialization;

namespace ViajantesTurismo.MigrationService.GovernedMigrations;

/// <summary>Provides typed JSON metadata for the execution report artifact.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(MigrationExecutionReport))]
internal sealed partial class MigrationReportJsonContext : JsonSerializerContext;
