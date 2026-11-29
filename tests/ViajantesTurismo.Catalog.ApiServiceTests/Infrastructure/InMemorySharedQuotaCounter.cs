using System.Collections.Concurrent;
using ViajantesTurismo.ServiceDefaults.RateLimiting;

namespace ViajantesTurismo.Catalog.ApiServiceTests.Infrastructure;

/// <summary>A shared quota store kept in memory, which several test hosts share as replicas share Redis.</summary>
internal sealed class InMemorySharedQuotaCounter : ISharedQuotaCounter
{
    private readonly ConcurrentDictionary<string, long> counts = new(StringComparer.Ordinal);
    private int increments;

    /// <summary>Gets or sets whether the store answers; an unavailable store throws <see cref="SharedQuotaUnavailableException"/>.</summary>
    public bool Available { get; set; } = true;

    /// <summary>Gets or sets the time the store reports until each window resets.</summary>
    public TimeSpan ResetsIn { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Gets how many increments the store answered.</summary>
    public int Increments => Volatile.Read(ref increments);

    /// <inheritdoc />
    public ValueTask<SharedQuotaCount> Increment(string key, int permits, TimeSpan window, CancellationToken ct)
    {
        if (!Available)
        {
            throw new SharedQuotaUnavailableException("The test store is unavailable.", new TimeoutException());
        }

        Interlocked.Increment(ref increments);
        var count = counts.AddOrUpdate(key, permits, (_, current) => current + permits);
        return ValueTask.FromResult(new SharedQuotaCount(count, ResetsIn));
    }
}
