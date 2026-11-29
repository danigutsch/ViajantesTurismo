using SharedKernel.AspNetCore.RateLimiting;

namespace ViajantesTurismo.Management.Web;

/// <summary>Configures rate limiting for Management Web.</summary>
internal static class ManagementWebRateLimiting
{
    /// <summary>Name of the rate limit policy applied to the sign-in endpoint.</summary>
    internal const string LoginPolicy = "management-login";

    /// <summary>The sign-in requests one remote address may start per window.</summary>
    internal const int LoginPermitLimit = 20;

    /// <summary>Adds the per-address fixed-window limit for starting a sign-in, rejected with Retry-After and no-store.</summary>
    public static IServiceCollection AddManagementWebRateLimiting(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddRateLimiter(options =>
        {
            options.AddRemoteIpFixedWindowPolicy(LoginPolicy, LoginPermitLimit, TimeSpan.FromMinutes(1));
            options.UseNoStoreRetryAfterRejection();
        });

        return services;
    }
}
