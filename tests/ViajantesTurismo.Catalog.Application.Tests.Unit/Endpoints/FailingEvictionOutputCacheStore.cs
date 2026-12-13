using Microsoft.AspNetCore.OutputCaching;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Endpoints;

/// <summary>Output cache that stores nothing and fails every eviction, counting the attempts.</summary>
internal sealed class FailingEvictionOutputCacheStore : IOutputCacheStore
{
    private int _evictionAttempts;

    /// <summary>Gets how many evictions were attempted.</summary>
    public int EvictionAttempts => Volatile.Read(ref _evictionAttempts);

    /// <inheritdoc />
    public ValueTask EvictByTagAsync(string tag, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _evictionAttempts);
        throw new InvalidOperationException("Simulated cache eviction failure.");
    }

    /// <inheritdoc />
    public ValueTask<byte[]?> GetAsync(string key, CancellationToken cancellationToken) => ValueTask.FromResult<byte[]?>(null);

    /// <inheritdoc />
    public ValueTask SetAsync(string key, byte[] value, string[]? tags, TimeSpan validFor, CancellationToken cancellationToken) =>
        ValueTask.CompletedTask;
}
