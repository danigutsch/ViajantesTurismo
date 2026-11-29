using StackExchange.Redis;

namespace ViajantesTurismo.ServiceDefaults.RateLimiting;

/// <summary>Counts shared fixed windows in Redis with one atomic script per decision.</summary>
/// <remarks>
/// The script increments the key and gives a new key its window as a millisecond expiry, so the first permit of a window starts
/// it and Redis removes the key when it ends. A key left without an expiry gets one too. Every replica runs the same script, so
/// Redis serializes their increments and none can overspend the window. A command that fails, or does not answer within
/// <see cref="CommandTimeout"/>, is reported as <see cref="SharedQuotaUnavailableException"/>.
/// </remarks>
internal sealed class RedisSharedQuotaCounter(IConnectionMultiplexer connection, TimeProvider timeProvider) : ISharedQuotaCounter
{
    /// <summary>The longest a decision waits for Redis before the caller falls back.</summary>
    public static readonly TimeSpan CommandTimeout = TimeSpan.FromMilliseconds(250);

    private const string Script = """
        local count = redis.call('INCRBY', KEYS[1], ARGV[2])
        local remaining = redis.call('PTTL', KEYS[1])
        if remaining < 0 then
            redis.call('PEXPIRE', KEYS[1], ARGV[1])
            remaining = tonumber(ARGV[1])
        end
        return { count, remaining }
        """;

    /// <inheritdoc />
    public async ValueTask<SharedQuotaCount> Increment(string key, int permits, TimeSpan window, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentOutOfRangeException.ThrowIfNegative(permits);
        ArgumentOutOfRangeException.ThrowIfLessThan(window, TimeSpan.FromMilliseconds(1));

        Task<RedisResult>? evaluation = null;
        RedisResult result;
        try
        {
            evaluation = connection.GetDatabase().ScriptEvaluateAsync(
                Script,
                [new RedisKey(key)],
                [(long)Math.Ceiling(window.TotalMilliseconds), permits]);
            result = await evaluation.WaitAsync(CommandTimeout, timeProvider, ct).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is RedisException or TimeoutException)
        {
            // Observe a late fault of an abandoned command instead of leaving it unobserved.
            _ = evaluation?.ContinueWith(static task => task.Exception, CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            throw new SharedQuotaUnavailableException("The shared quota store did not answer.", exception);
        }

        var values = (RedisResult[]?)result
            ?? throw new SharedQuotaUnavailableException("The shared quota store returned no count.");
        return new SharedQuotaCount((long)values[0], TimeSpan.FromMilliseconds(Math.Max((long)values[1], 0)));
    }
}
