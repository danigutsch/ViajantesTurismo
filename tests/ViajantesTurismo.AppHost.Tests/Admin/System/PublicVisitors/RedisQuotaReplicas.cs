using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SharedKernel.AspNetCore.RateLimiting;
using SharedKernel.IntegrationTesting;
using ViajantesTurismo.ServiceDefaults.RateLimiting;

namespace ViajantesTurismo.AppHost.Tests.Admin.System.PublicVisitors;

/// <summary>
/// Two shared rate-limit stores registered the way Public Web and Catalog register theirs, each on its own connection to the run's
/// Redis container, as two replicas hold them.
/// </summary>
internal sealed class RedisQuotaReplicas : IDisposable
{
    private const string ConnectionName = "cache";

    private readonly IHost first;
    private readonly IHost second;

    private RedisQuotaReplicas(IHost first, IHost second)
    {
        this.first = first;
        this.second = second;
    }

    /// <summary>Gets the store of the first replica.</summary>
    public ISharedFixedWindowStore First => first.Services.GetRequiredService<ISharedFixedWindowStore>();

    /// <summary>Gets the store of the second replica.</summary>
    public ISharedFixedWindowStore Second => second.Services.GetRequiredService<ISharedFixedWindowStore>();

    /// <summary>Registers both replicas' stores on the given Redis connection string; each connects on its first decision.</summary>
    public static RedisQuotaReplicas Connect(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        var first = Build(connectionString);
        try
        {
            return new RedisQuotaReplicas(first, Build(connectionString));
        }
        catch
        {
            first.Dispose();
            throw;
        }
    }

    /// <summary>Registers both replicas' stores on the given Redis connection string and waits until both answer from Redis.</summary>
    public static async Task<RedisQuotaReplicas> Connected(string connectionString, CancellationToken ct)
    {
        var replicas = Connect(connectionString);
        try
        {
            await replicas.WaitUntilConnected(ct);
            return replicas;
        }
        catch
        {
            replicas.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Waits until both stores answer from Redis. Each store connects on its first decision and counts that connection in its
    /// 250 millisecond budget, so a slow first connection would report the store as unavailable.
    /// </summary>
    public async Task WaitUntilConnected(CancellationToken ct)
    {
        var key = NewKey();
        _ = await Eventually.Until(
            async ct =>
            {
                try
                {
                    _ = await First.Increment(key, 0, TimeSpan.FromSeconds(1), ct);
                    _ = await Second.Increment(key, 0, TimeSpan.FromSeconds(1), ct);
                    return "connected";
                }
                catch (SharedFixedWindowStoreUnavailableException)
                {
                    return null;
                }
            },
            TimeSpan.FromSeconds(30),
            ct);
    }

    /// <summary>Returns a partition key no other test uses; the store prefixes it with the application's key prefix.</summary>
    public static string NewKey() => $"hosted-test:{Guid.CreateVersion7():N}";

    /// <inheritdoc />
    public void Dispose()
    {
        first.Dispose();
        second.Dispose();
    }

    private static IHost Build(string connectionString)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration[$"ConnectionStrings:{ConnectionName}"] = connectionString;
        builder.AddSharedRateLimitStore(ConnectionName);
        return builder.Build();
    }
}
