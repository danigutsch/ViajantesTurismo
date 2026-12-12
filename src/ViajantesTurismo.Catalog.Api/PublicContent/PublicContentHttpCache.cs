using SharedKernel.HttpCaching.AspNetCore;
using ViajantesTurismo.Catalog.Contracts.Http;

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
            if (httpContext.Request.Path.StartsWithSegments(PathPrefix, StringComparison.OrdinalIgnoreCase)
                && httpContext.Request.Query.TryGetValue(PublicContentCultureQuery.Culture, out var requested))
            {
                NormalizeCulture(httpContext.Request, requested.ToString());
            }

            await next(httpContext);
        });
    }

    private static void NormalizeCulture(HttpRequest request, string requested)
    {
        var query = new List<KeyValuePair<string, string?>>();
        foreach (var (key, values) in request.Query)
        {
            if (key.Equals(PublicContentCultureQuery.Culture, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            query.AddRange(values.Select(value => new KeyValuePair<string, string?>(key, value)));
        }

        if (!string.IsNullOrWhiteSpace(requested))
        {
            query.Add(new KeyValuePair<string, string?>(
                PublicContentCultureQuery.Culture, HttpCacheCultures.Normalize(requested) ?? InvalidCultureCacheKey));
        }

        request.QueryString = QueryString.Create(query);
    }
}
