using Microsoft.Extensions.Hosting;
using SharedKernel.AspNetCore.RateLimiting.Redis;

namespace ViajantesTurismo.ServiceDefaults.RateLimiting;

/// <summary>
/// Registers the Redis store from which every Public Web and Catalog replica spends the visitor allowances of its shared
/// rate-limit policies.
/// </summary>
/// <remarks>
/// <para>
/// The store, the partition limiter, the key digest and the telemetry come from SharedKernel; this application owns the key prefix
/// and the degraded-mode decision. Each host keeps its policy names, limits and routes, and registers each shared policy with
/// <c>AddSharedRemoteIpFixedWindowPolicy</c> from <c>SharedKernel.AspNetCore.RateLimiting</c>. Trusted forwarded headers must run
/// before the limiter.
/// </para>
/// <para>
/// Degraded mode: public reads stay available. When Redis does not answer, each policy admits on a process-local allowance with the
/// same limit, so each replica still limits a visitor, and the outage is counted and logged. Redis has no readiness check, so an
/// outage never takes a replica out of service. Without the connection string each process enforces the allowance alone.
/// </para>
/// </remarks>
public static class SharedRateLimitingExtensions
{
    /// <summary>The prefix of every visitor quota key, so the application's counts stay apart in a Redis it shares.</summary>
    public const string KeyPrefix = "vt:rate-limit:";

    /// <summary>
    /// Registers the shared rate-limit telemetry and, when the named connection string is configured, the Redis store with the
    /// application's key prefix.
    /// </summary>
    /// <typeparam name="TBuilder">The host builder type.</typeparam>
    /// <param name="builder">The host builder.</param>
    /// <param name="connectionName">The name of the Redis connection string, such as the cache resource.</param>
    /// <returns>The same builder.</returns>
    public static TBuilder AddSharedRateLimitStore<TBuilder>(this TBuilder builder, string connectionName)
        where TBuilder : IHostApplicationBuilder =>
        builder.AddRedisSharedFixedWindowStore(connectionName, KeyPrefix);
}
