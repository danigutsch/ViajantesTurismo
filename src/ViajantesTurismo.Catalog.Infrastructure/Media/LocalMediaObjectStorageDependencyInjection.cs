using SharedKernel.ObjectStorage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace ViajantesTurismo.Catalog.Infrastructure.Media;

/// <summary>
/// Provides extension methods for local media object storage.
/// </summary>
internal static class LocalMediaObjectStorageDependencyInjection
{
    /// <summary>
    /// Adds local filesystem media object storage.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The configured service collection.</returns>
    public static IServiceCollection AddLocalMediaObjectStorage(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddOptions<LocalMediaObjectStorageOptions>()
            .BindConfiguration(LocalMediaObjectStorageOptions.SectionName)
            .ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<
                IValidateOptions<LocalMediaObjectStorageOptions>,
                LocalMediaObjectStorageOptionsValidator>());
        services.TryAddScoped<IObjectStore>(provider => LocalMediaObjectStorage.CreateStore(
            provider.GetRequiredService<IOptions<LocalMediaObjectStorageOptions>>().Value));
        return services;
    }
}
