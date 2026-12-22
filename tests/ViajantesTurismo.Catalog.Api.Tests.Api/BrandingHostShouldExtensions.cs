using Microsoft.AspNetCore.OutputCaching;

namespace ViajantesTurismo.Catalog.Api.Tests.Api;

/// <summary>Assertions about the Branding services of a composed host.</summary>
internal static class BrandingHostShouldExtensions
{
    /// <summary>Verifies that the services needed by the mapped Branding mutation endpoints resolve from the host.</summary>
    public static void ShouldResolveMappedMutationDependencies(this WebApplicationFactory<CatalogApiMarker> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);

        using var scope = factory.Services.CreateScope();
        _ = scope.ServiceProvider.GetRequiredService<IBrandingSettingsStore>();
        _ = scope.ServiceProvider.GetRequiredService<IOutputCacheStore>();
    }
}
