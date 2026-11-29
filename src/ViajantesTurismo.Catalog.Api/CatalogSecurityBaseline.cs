using SharedKernel.AspNetCore;
using SharedKernel.AspNetCore.RateLimiting;
using ViajantesTurismo.ServiceDefaults.RateLimiting;

namespace ViajantesTurismo.Catalog.Api;

/// <summary>Registers CORS and rate limiting for the Catalog API.</summary>
internal static class CatalogSecurityBaseline
{
    /// <summary>Name of the CORS policy.</summary>
    public const string CorsPolicyName = "catalog-api-cors";

    /// <summary>Name of the rate limit policy for public reads.</summary>
    public const string PublicReadRateLimitPolicy = "catalog-public-read";

    /// <summary>Name of the rate limit policy for mutations.</summary>
    public const string MutationRateLimitPolicy = "catalog-mutation";

    /// <summary>Requests allowed per resolved visitor per minute on public reads, across every Catalog replica.</summary>
    public const int PublicReadPermitLimit = 240;

    /// <summary>
    /// Adds the Catalog CORS policy and remote-IP fixed-window rate limits: public reads spend one allowance per visitor from the
    /// shared quota store across every replica, while the Admin-only mutation limit stays process-local.
    /// </summary>
    public static IServiceCollection AddCatalogSecurityBaseline(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddCors(options => options.AddConfiguredOriginsPolicy(
            CorsPolicyName,
            configuration.GetSection("Security:Cors:AllowedOrigins")));

        services.AddRateLimiter(options => SharedRateLimitingExtensions
            .AddSharedRemoteIpFixedWindowPolicy(options, PublicReadRateLimitPolicy, PublicReadPermitLimit, TimeSpan.FromMinutes(1))
            .AddRemoteIpFixedWindowPolicy(MutationRateLimitPolicy, 20, TimeSpan.FromMinutes(1)));

        return services;
    }
}
