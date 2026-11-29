using StackExchange.Redis;
using ViajantesTurismo.ServiceDefaults.RateLimiting;

namespace ViajantesTurismo.HostedTests.Admin.System.PublicVisitors;

/// <summary>Two Redis quota stores on separate connections to the run's Redis container, as two replicas hold them.</summary>
internal sealed class RedisQuotaReplicas : IAsyncDisposable
{
    private readonly ConnectionMultiplexer firstConnection;
    private readonly ConnectionMultiplexer secondConnection;
    private readonly RedisSharedQuotaCounter first;
    private readonly RedisSharedQuotaCounter second;

    private RedisQuotaReplicas(ConnectionMultiplexer firstConnection, ConnectionMultiplexer secondConnection)
    {
        this.firstConnection = firstConnection;
        this.secondConnection = secondConnection;
        first = new RedisSharedQuotaCounter(firstConnection, TimeProvider.System);
        second = new RedisSharedQuotaCounter(secondConnection, TimeProvider.System);
    }

    /// <summary>Gets the store of the first replica.</summary>
    public ISharedQuotaCounter First => first;

    /// <summary>Gets the store of the second replica.</summary>
    public ISharedQuotaCounter Second => second;

    /// <summary>Connects both replicas to the given Redis connection string.</summary>
    public static async Task<RedisQuotaReplicas> Connect(string connectionString)
    {
        var first = await ConnectionMultiplexer.ConnectAsync(connectionString);
        try
        {
            return new RedisQuotaReplicas(first, await ConnectionMultiplexer.ConnectAsync(connectionString));
        }
        catch
        {
            await first.DisposeAsync();
            throw;
        }
    }

    /// <summary>Returns a key no other test uses.</summary>
    public static string NewKey() => $"vt:rate-limit:hosted-test:{Guid.CreateVersion7():N}";

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await firstConnection.DisposeAsync();
        await secondConnection.DisposeAsync();
    }
}
