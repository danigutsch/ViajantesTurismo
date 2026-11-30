using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using SharedKernel.Testing.AspNetCore;
using ViajantesTurismo.MigrationService;

namespace ViajantesTurismo.Admin.UnitTests.MigrationService;

/// <summary>Resolves the schema owner the initializer would use for an environment and a configured value.</summary>
internal static class SchemaChangeOwnership
{
    /// <summary>
    /// Resolves the validated owner in <paramref name="environmentName"/>, with <c>SchemaChanges:Owner</c> set to
    /// <paramref name="configuredOwner"/> or left unset when it is <see langword="null"/>.
    /// </summary>
    public static SchemaChangeOwner Resolve(string environmentName, string? configuredOwner)
    {
        var settings = new Dictionary<string, string?>(StringComparer.Ordinal);
        if (configuredOwner is not null)
        {
            settings["SchemaChanges:Owner"] = configuredOwner;
        }

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        services.AddSingleton<IHostEnvironment>(new TestHostEnvironment("ViajantesTurismo.MigrationService.Tests")
        {
            EnvironmentName = environmentName,
        });
        services.AddSchemaChangeOwnership();
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IOptions<SchemaChangeOptions>>().Value.Owner;
    }
}
