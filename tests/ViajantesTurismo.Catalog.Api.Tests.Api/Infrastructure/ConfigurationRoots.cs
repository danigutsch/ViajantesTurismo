using Microsoft.Extensions.Configuration;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>Builds in-memory configuration roots from the keys a test sets.</summary>
internal static class ConfigurationRoots
{
    /// <summary>Creates a root that holds exactly the given keys.</summary>
    public static IConfigurationRoot With(params (string Key, string Value)[] settings) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(settings.ToDictionary(setting => setting.Key, setting => (string?)setting.Value, StringComparer.Ordinal))
            .Build();
}
