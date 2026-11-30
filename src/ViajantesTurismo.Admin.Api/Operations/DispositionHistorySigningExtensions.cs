using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using ViajantesTurismo.Admin.Application.Documents;

namespace ViajantesTurismo.Admin.Api.Operations;

/// <summary>Registers the disposition history signing keys of the Admin API host.</summary>
internal static class DispositionHistorySigningExtensions
{
    /// <summary>
    /// Binds the signing keys from configuration, validates them when the host starts and hands them to the export and the
    /// replay. Call it after the Application services are added.
    /// </summary>
    /// <param name="services">The services of the Admin API host.</param>
    /// <returns>The same services.</returns>
    public static IServiceCollection AddDispositionHistorySigning(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddOptions<DispositionHistorySigningOptions>()
            .Configure<IConfiguration>(Bind)
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<DispositionHistorySigningOptions>, DispositionHistorySigningOptionsValidator>();
        services.Replace(ServiceDescriptor.Singleton(provider =>
        {
            _ = provider.GetRequiredService<IOptions<DispositionHistorySigningOptions>>().Value.TryBuildKeyRing(out var keyRing);
            return new DocumentDispositionHistorySigning(keyRing);
        }));
        return services;
    }

    // Read by key, without reflection, so the binding stays compatible with trimming and Native AOT.
    private static void Bind(DispositionHistorySigningOptions options, IConfiguration configuration)
    {
        var section = configuration.GetSection(DispositionHistorySigningOptions.SectionName);
        options.KeyId = section[nameof(DispositionHistorySigningOptions.KeyId)];
        options.Key = section[nameof(DispositionHistorySigningOptions.Key)];
        foreach (var key in section.GetSection(nameof(DispositionHistorySigningOptions.VerificationKeys)).GetChildren())
        {
            options.VerificationKeys.Add(new DispositionHistoryVerificationKeyOptions
            {
                KeyId = key[nameof(DispositionHistoryVerificationKeyOptions.KeyId)],
                Key = key[nameof(DispositionHistoryVerificationKeyOptions.Key)],
            });
        }
    }
}
