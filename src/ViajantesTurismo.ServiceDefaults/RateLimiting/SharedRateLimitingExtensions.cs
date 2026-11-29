using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using StackExchange.Redis;

namespace ViajantesTurismo.ServiceDefaults.RateLimiting;

/// <summary>
/// Registers the shared quota store and the remote-IP fixed-window policies that spend one allowance across every replica of a host.
/// </summary>
/// <remarks>
/// Each host owns its policy names, limits and routes. A policy registered here counts in the shared store when the host has one,
/// and otherwise enforces its allowance in each process, as <c>AddRemoteIpFixedWindowPolicy</c> from SharedKernel does. When the
/// store does not answer, the policy falls back to the process-local allowance: public reads stay available, each replica still
/// limits a visitor, and every fallback is counted and the outage logged. Trusted forwarded headers must run before the limiter.
/// </remarks>
public static class SharedRateLimitingExtensions
{
    private const string KeyPrefix = "vt:rate-limit";
    private const string UnknownRemoteAddress = "local";

    /// <summary>
    /// Registers the shared quota telemetry and, when the named connection string is configured, a Redis client and the shared quota
    /// store on it.
    /// </summary>
    /// <remarks>
    /// The Redis client keeps reconnecting after a failure, fails commands at once while it is disconnected and adds no health check:
    /// a Redis outage degrades the quotas to process-local allowances instead of taking every replica out of service.
    /// </remarks>
    /// <typeparam name="TBuilder">The host builder type.</typeparam>
    /// <param name="builder">The host builder.</param>
    /// <param name="connectionName">The name of the Redis connection string, such as the cache resource.</param>
    /// <returns>The same builder.</returns>
    public static TBuilder AddSharedRateLimitStore<TBuilder>(this TBuilder builder, string connectionName)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionName);

        builder.Services.TryAddSingleton<SharedQuotaTelemetry>();
        if (string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString(connectionName)))
        {
            return builder;
        }

        builder.AddRedisClient(
            connectionName,
            static settings => settings.DisableHealthChecks = true,
            static options =>
            {
                options.AbortOnConnectFail = false;
                options.BacklogPolicy = BacklogPolicy.FailFast;
            });
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.TryAddSingleton<ISharedQuotaCounter, RedisSharedQuotaCounter>();
        return builder;
    }

    /// <summary>
    /// Adds a fixed-window policy partitioned by remote IP address whose allowance every replica shares through the shared quota
    /// store, and sets the rejection status to 429.
    /// </summary>
    /// <remarks>
    /// The host must call <see cref="AddSharedRateLimitStore{TBuilder}"/>. Store keys hold a SHA-256 digest of the address rather
    /// than the address, and expire with their window. IPv4-mapped IPv6 addresses count as their IPv4 address.
    /// </remarks>
    /// <param name="options">The rate limiter options.</param>
    /// <param name="policyName">The application-owned policy name.</param>
    /// <param name="permitLimit">The permits each window allows a visitor.</param>
    /// <param name="window">The window length.</param>
    /// <returns>The same options.</returns>
    public static RateLimiterOptions AddSharedRemoteIpFixedWindowPolicy(
        this RateLimiterOptions options,
        string policyName,
        int permitLimit,
        TimeSpan window)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(policyName);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(permitLimit);
        ArgumentOutOfRangeException.ThrowIfLessThan(window, TimeSpan.FromMilliseconds(1));

        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.AddPolicy(policyName, httpContext =>
        {
            var visitor = RemoteIpPartitionKey(httpContext.Connection.RemoteIpAddress);
            var services = httpContext.RequestServices;
            var telemetry = services.GetService<SharedQuotaTelemetry>()
                ?? throw new InvalidOperationException(
                    $"Rate-limit policy '{policyName}' needs {nameof(AddSharedRateLimitStore)} on the host builder.");
            var counter = services.GetService<ISharedQuotaCounter>();
            if (counter is null)
            {
                telemetry.ProcessLocal(policyName);
                return RateLimitPartition.GetFixedWindowLimiter(visitor, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = window,
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
            }

            return RateLimitPartition.Get(visitor, key => new SharedFixedWindowRateLimiter(
                policyName, StoreKey(policyName, key), permitLimit, window, counter, telemetry));
        });

        return options;
    }

    private static string RemoteIpPartitionKey(IPAddress? remoteIpAddress)
    {
        if (remoteIpAddress is null)
        {
            return UnknownRemoteAddress;
        }

        return remoteIpAddress.IsIPv4MappedToIPv6
            ? remoteIpAddress.MapToIPv4().ToString()
            : remoteIpAddress.ToString();
    }

    private static string StoreKey(string policyName, string visitor)
    {
        Span<byte> digest = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(Encoding.UTF8.GetBytes(visitor), digest);
        return string.Create(CultureInfo.InvariantCulture, $"{KeyPrefix}:{policyName}:{Convert.ToHexStringLower(digest[..16])}");
    }
}
