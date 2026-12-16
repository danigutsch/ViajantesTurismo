using SharedKernel.HttpCaching.AspNetCore;
using ViajantesTurismo.Catalog.Contracts.Http;
using ViajantesTurismo.Catalog.Domain.PublicContent;

namespace ViajantesTurismo.Catalog.Api.PublicContent;

/// <summary>Cache area, tag and header settings for public content responses.</summary>
internal static class PublicContentHttpCache
{
    /// <summary>Cache invalidation area name.</summary>
    public const string Area = "public-content";

    /// <summary>Cache tag applied to responses.</summary>
    public const string Tag = "public-content";

    /// <summary>Time public responses stay fresh.</summary>
    public static readonly TimeSpan Freshness = TimeSpan.FromSeconds(60);

    private const string InvalidCultureCacheKey = "invalid";

    private static readonly HttpCacheCultures Cultures = new(PublicContentCultures.Supported.Cultures.Select(static culture => culture.Value));

    private static readonly string PathPrefix =
        $"/api/{CatalogOpenApiDocuments.CurrentApiVersion.RouteSegment}/public/catalog/content";

    /// <summary>Sets public cache headers using the freshness window.</summary>
    public static void SetPublicHeaders(HttpContext httpContext)
    {
        HttpCacheHeaders.SetPublic(httpContext, Freshness);
    }

    /// <summary>
    /// Rewrites the culture query of public content requests to its canonical value, so each supported culture has one
    /// output-cache key and every unsupported culture shares the invalid key.
    /// </summary>
    public static IApplicationBuilder UsePublicContentCultureNormalization(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        return app.Use(static async (httpContext, next) =>
        {
            if (httpContext.Request.Path.StartsWithSegments(PathPrefix, StringComparison.OrdinalIgnoreCase))
            {
                Cultures.NormalizeQueryAliases(httpContext, PublicContentCultureQuery.Culture, invalidCultureValue: InvalidCultureCacheKey);
            }

            await next(httpContext);
        });
    }
}
