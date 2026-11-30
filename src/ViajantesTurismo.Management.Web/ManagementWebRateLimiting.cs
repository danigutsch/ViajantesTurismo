using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using SharedKernel.AspNetCore.RateLimiting;

namespace ViajantesTurismo.Management.Web;

/// <summary>Configures rate limiting for Management Web.</summary>
internal static class ManagementWebRateLimiting
{
    /// <summary>
    /// Name of the rate limit policy applied to the sign-in endpoint. An anonymous request to any other protected path is
    /// redirected to that endpoint, so no path starts a sign-in outside this limit.
    /// </summary>
    internal const string LoginPolicy = "management-login";

    /// <summary>The sign-in requests one remote address may start per window unless the deployment configures another limit.</summary>
    internal const int LoginPermitLimit = 20;

    /// <summary>
    /// Adds the per-address fixed-window limit for starting a sign-in, rejected with Retry-After and no-store. The limit
    /// comes from <see cref="ManagementSignInRateLimitOptions" /> and is validated at startup.
    /// </summary>
    public static IServiceCollection AddManagementWebRateLimiting(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<IValidateOptions<ManagementSignInRateLimitOptions>, ManagementSignInRateLimitOptionsValidator>();
        services.AddOptions<ManagementSignInRateLimitOptions>()
            .BindConfiguration(ManagementSignInRateLimitOptions.SectionName)
            .ValidateOnStart();
        services.AddRateLimiter(static options => options.UseNoStoreRetryAfterRejection());
        services.AddOptions<RateLimiterOptions>()
            .Configure<IOptions<ManagementSignInRateLimitOptions>>(static (options, signIn) =>
                options.AddRemoteIpFixedWindowPolicy(LoginPolicy, signIn.Value.PermitsPerMinute, TimeSpan.FromMinutes(1)));

        return services;
    }
}
