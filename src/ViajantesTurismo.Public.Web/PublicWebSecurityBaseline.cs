using SharedKernel.AspNetCore.RateLimiting;
using ViajantesTurismo.ServiceDefaults.RateLimiting;

namespace ViajantesTurismo.Public.Web;

/// <summary>Configures rate limiting for Public Web.</summary>
internal static class PublicWebSecurityBaseline
{
    /// <summary>Name of the rate limit policy applied to public read endpoints.</summary>
    internal const string PublicReadRateLimitPolicy = "public-web-read";

    /// <summary>
    /// Adds the per-visitor fixed-window admission limit that every Public Web replica spends from the shared quota store, and a
    /// no-store rejection response with Retry-After.
    /// </summary>
    /// <remarks>
    /// Without a configured store each process enforces the allowance alone. While the store does not answer, public reads stay
    /// available on each process's own allowance; see <c>docs/operations/public-visitor-deployment-validation.md</c>.
    /// </remarks>
    public static IServiceCollection AddPublicWebSecurityBaseline(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddRateLimiter(options =>
        {
            SharedRateLimitingExtensions.AddSharedRemoteIpFixedWindowPolicy(options, PublicReadRateLimitPolicy, 120, TimeSpan.FromMinutes(1));
            options.UseNoStoreRetryAfterRejection();
        });

        return services;
    }
}
