using SharedKernel.AspNetCore;
using SharedKernel.Branding;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Public.Web.Branding;

/// <summary>Configures the anonymous Branding client for the public site.</summary>
internal static class PublicBrandingServiceCollectionExtensions
{
    /// <summary>
    /// Registers the clients that load the public theme and logo from Catalog, with the forwarded client IP so each visitor spends
    /// their own quota.
    /// </summary>
    internal static IServiceCollection AddPublicBranding(this IServiceCollection services)
    {
        var catalog = new Uri($"https+http://{ResourceNames.CatalogApi}");
        services.AddHttpClient<IBrandingApiClient, BrandingApiClient>(client => client.BaseAddress = catalog)
            .AddForwardedClientIp();
        services.AddHttpClient<PublicBrandLogoClient>(client =>
            {
                client.BaseAddress = catalog;
                client.MaxResponseContentBufferSize = PublicBrandLogoClient.MaxLogoBytes;
            })
            .AddForwardedClientIp();
        return services;
    }
}
