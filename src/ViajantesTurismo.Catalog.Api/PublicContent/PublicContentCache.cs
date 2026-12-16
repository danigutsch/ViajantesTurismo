using Microsoft.AspNetCore.OutputCaching;
using SharedKernel.HttpCaching.AspNetCore;

namespace ViajantesTurismo.Catalog.Api.PublicContent;

/// <summary>Clears the cached public responses that contain public content.</summary>
/// <param name="outputCacheStore">The store that holds the cached responses.</param>
/// <param name="logger">Logs whether the cache was cleared.</param>
internal sealed class PublicContentCache(IOutputCacheStore outputCacheStore, ILogger<PublicContentCache> logger)
{
    /// <summary>Clears the cache after content was stored. A failure is logged and not thrown, because the content is already saved.</summary>
    public async Task Invalidate()
    {
        var eviction = await outputCacheStore.TryEvictByTag(PublicContentHttpCache.Tag);
        if (eviction.Succeeded)
        {
            logger.PublicCacheAreaInvalidated(PublicContentHttpCache.Area);
        }
        else
        {
            logger.PublicCacheAreaInvalidationFailed(PublicContentHttpCache.Area, eviction.Failure!.GetType().Name);
        }
    }
}
