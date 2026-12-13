using SharedKernel.AspNetCore;
using SharedKernel.AspNetCore.RateLimiting;

namespace ViajantesTurismo.Branding.AspNetCore;

/// <summary>Registers CORS and rate limiting for the Branding API.</summary>
internal static class BrandingSecurityBaseline
{
    /// <summary>Name of the Branding CORS policy.</summary>
    public const string CorsPolicyName = "branding-api-cors";

    /// <summary>Rate limit policy name for public reads.</summary>
    public const string PublicReadRateLimitPolicy = "branding-public-read";

    /// <summary>Rate limit policy name for management mutations.</summary>
    public const string MutationRateLimitPolicy = "branding-mutation";

    /// <summary>Requests allowed per resolved visitor per minute on public reads, across every replica of the host.</summary>
    /// <remarks>Public Web reads the settings once for each page and stylesheet, so this stays above its own per-visitor allowance.</remarks>
    public const int PublicReadPermitLimit = 240;

    /// <summary>
    /// Adds the Branding CORS policy and remote-IP rate limits: public reads spend one allowance per visitor from the shared quota
    /// store, while the mutation limit stays process-local.
    /// </summary>
    public static IServiceCollection AddBrandingSecurityBaseline(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddCors(options => options.AddConfiguredOriginsPolicy(
            CorsPolicyName,
            configuration.GetSection("Security:Cors:AllowedOrigins")));

        services.AddRateLimiter(options => options
            .AddSharedRemoteIpFixedWindowPolicy(PublicReadRateLimitPolicy, PublicReadPermitLimit, TimeSpan.FromMinutes(1))
            .AddRemoteIpFixedWindowPolicy(MutationRateLimitPolicy, 20, TimeSpan.FromMinutes(1)));

        return services;
    }
}
