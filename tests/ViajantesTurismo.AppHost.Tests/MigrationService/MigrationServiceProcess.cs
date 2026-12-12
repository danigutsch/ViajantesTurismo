using System.Collections;
using SharedKernel.Testing;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.AppHost.Tests.MigrationService;

/// <summary>Runs the migration service executable as an operator would start it.</summary>
internal static class MigrationServiceProcess
{
    /// <summary>Runs the executable in Production with empty connection strings, so its host cannot reach a database.</summary>
    public static async Task<TestProcessResult> RunWithoutDatabase(IReadOnlyList<string> arguments, CancellationToken ct) =>
        await Run(arguments, new MigrationServiceDatabases(string.Empty, string.Empty, string.Empty), ct);

    /// <summary>Runs the executable in Production against <paramref name="databases" />.</summary>
    public static async Task<TestProcessResult> Run(
        IReadOnlyList<string> arguments, MigrationServiceDatabases databases, CancellationToken ct)
    {
        using var scratch = new TemporaryDirectory();
        var environment = Environment.GetEnvironmentVariables().Cast<DictionaryEntry>()
            .Select(static entry => (string)entry.Key)
            .Where(static key => key.StartsWith("ConnectionStrings__", StringComparison.OrdinalIgnoreCase)
                || key.StartsWith("ConnectionStrings:", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(static key => key, static _ => (string?)null, StringComparer.Ordinal);
        environment["DOTNET_ENVIRONMENT"] = "Production";
        environment[$"ConnectionStrings__{ResourceNames.AdminDatabase}"] = databases.Admin;
        environment[$"ConnectionStrings__{ResourceNames.CatalogDatabase}"] = databases.Catalog;
        environment[$"ConnectionStrings__{ResourceNames.SecurityDatabase}"] = databases.Security;
        string[] processArguments = [Path.Combine(AppContext.BaseDirectory, "ViajantesTurismo.MigrationService.dll"), .. arguments];
        return await TestProcess.Run("dotnet", scratch.Path, processArguments, ct, environment);
    }
}
