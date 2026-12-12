using Microsoft.AspNetCore.OutputCaching;
using SharedKernel.BuildingBlocks;

namespace ViajantesTurismo.Catalog.Api.PublicContent;

/// <summary>Clears the cached public responses that contain public content.</summary>
/// <param name="outputCacheStore">The store that holds the cached responses.</param>
/// <param name="logger">Logs whether the cache was cleared.</param>
internal sealed class PublicContentCache(IOutputCacheStore outputCacheStore, ILogger<PublicContentCache> logger)
{
    /// <summary>Clears the cache after content was stored. A failure is logged and not thrown, because the content is already saved.</summary>
    public async Task Invalidate()
    {
        try
        {
            await outputCacheStore.EvictByTagAsync(PublicContentHttpCache.Tag, CancellationToken.None);
            logger.PublicCacheAreaInvalidated(PublicContentHttpCache.Area);
        }
        catch (Exception exception) when (exception.ShouldHandleAsFailure(CancellationToken.None))
        {
            logger.PublicCacheAreaInvalidationFailed(PublicContentHttpCache.Area, exception.GetType().Name);
        }
    }
}
