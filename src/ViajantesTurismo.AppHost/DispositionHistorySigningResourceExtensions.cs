using System.Security.Cryptography;
using Aspire.Hosting.Dotnet;

namespace ViajantesTurismo.AppHost;

/// <summary>Gives the Admin API a signing key for disposition history exports when running locally.</summary>
/// <remarks>
/// A deployment supplies its own key from its secret store. A run generates one in memory, so the export and the replay
/// work without manual setup. The key lasts for that run only: an export signed in one run is refused in the next unless
/// the AppHost configuration sets the key itself.
/// </remarks>
internal static class DispositionHistorySigningResourceExtensions
{
    private const string KeyIdConfigurationKey = "Documents:DispositionHistory:Signing:KeyId";
    private const string KeyConfigurationKey = "Documents:DispositionHistory:Signing:Key";
    private const string KeyIdEnvironmentVariable = "Documents__DispositionHistory__Signing__KeyId";
    private const string KeyEnvironmentVariable = "Documents__DispositionHistory__Signing__Key";
    private const string GeneratedKeyId = "local-run";
    private const int KeyBytes = 32;

    /// <summary>Passes the configured signing key to the Admin API, or a key generated for this run.</summary>
    /// <param name="api">The Admin API resource.</param>
    /// <returns>The same resource builder.</returns>
    public static IResourceBuilder<DotnetProjectResource> WithDispositionHistorySigning(this IResourceBuilder<DotnetProjectResource> api)
    {
        ArgumentNullException.ThrowIfNull(api);

        if (!api.ApplicationBuilder.ExecutionContext.IsRunMode)
        {
            return api;
        }

        var configuration = api.ApplicationBuilder.Configuration;
        var configuredKey = configuration[KeyConfigurationKey];
        return string.IsNullOrWhiteSpace(configuredKey)
            ? api.WithEnvironment(KeyIdEnvironmentVariable, GeneratedKeyId)
                .WithEnvironment(KeyEnvironmentVariable, Convert.ToBase64String(RandomNumberGenerator.GetBytes(KeyBytes)))
            : api.WithEnvironment(KeyIdEnvironmentVariable, configuration[KeyIdConfigurationKey])
                .WithEnvironment(KeyEnvironmentVariable, configuredKey);
    }
}
