using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Polly.CircuitBreaker;
using Polly.Timeout;
using SharedKernel.AspNetCore.Consent;
using SharedKernel.AspNetCore.Localization;
using SharedKernel.AspNetCore.Seo;
using SharedKernel.Branding;
using SharedKernel.Blazor.Site.Theming;
using SharedKernel.BuildingBlocks;
using SharedKernel.HttpCaching.AspNetCore;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Public.Web.Branding;
using ViajantesTurismo.Public.Web.Catalog;
using ViajantesTurismo.Public.Web.Components;
using ViajantesTurismo.Public.Web.Privacy;

namespace ViajantesTurismo.Public.Web;

/// <summary>Maps the Public Web endpoints: error, robots.txt, sitemap, theme stylesheet, brand logo, catalog media, consent, language choice and Razor components.</summary>
internal static class PublicWebEndpoints
{
    private const string SitemapPath = "/sitemap.xml";

    /// <summary>Path of the stylesheet that renders the brand theme; pages link it with the theme hash as <c>v</c>.</summary>
    internal const string ThemeStylesheetPath = "/theme.css";

    /// <summary>Endpoint name of the public media-by-rendition route.</summary>
    internal const string PublicMediaByRenditionEndpointName = "public-media-by-rendition";

    private static readonly string[] StaticPagePaths = ["/", "/group-bike-tours", "/gallery", PrivacyPages.CookiePolicyPath, PrivacyPages.PrivacyNoticePath];

    /// <summary>Maps the Public Web endpoints onto the route builder.</summary>
    internal static IEndpointRouteBuilder MapPublicWebEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapGet("/Error", (HttpContext httpContext) =>
            {
                PublicWebHttpCache.SetNoStore(httpContext);
                return Results.Problem();
            })
            .ExcludeFromDescription();

        var sitemapOptions = app.ServiceProvider.GetRequiredService<IOptions<CanonicalOriginOptions>>().Value;
        var sitemapUri = new PublicSiteLinks(sitemapOptions).Absolute(SitemapPath);
        app.MapRobotsTxt($"User-agent: *\nAllow: /\nSitemap: {sitemapUri.AbsoluteUri}")
            .ExcludeFromDescription();

        app.MapGet(SitemapPath, GetSitemap)
            .RequireRateLimiting(PublicWebSecurityBaseline.PublicReadRateLimitPolicy)
            .ExcludeFromDescription();

        app.MapVersionedStylesheet(ThemeStylesheetPath, LoadThemeStylesheet)
            .RequireRateLimiting(PublicWebSecurityBaseline.PublicReadRateLimitPolicy)
            .ExcludeFromDescription();

        app.MapGet("/catalog/media/{id:guid}/{width:int}/{format}", GetPublicMedia)
            .RequireRateLimiting(PublicWebSecurityBaseline.PublicReadRateLimitPolicy)
            .WithName(PublicMediaByRenditionEndpointName)
            .ExcludeFromDescription();

        app.MapGet(PublicBrandLogoClient.Route, GetBrandLogo)
            .RequireRateLimiting(PublicWebSecurityBaseline.PublicReadRateLimitPolicy)
            .ExcludeFromDescription();

        app.MapConsent();

        app.MapCultureChoice(PublicSiteCultures.Supported)
            .RequireRateLimiting(PublicWebSecurityBaseline.PublicReadRateLimitPolicy)
            .ExcludeFromDescription();

        app.MapStaticAssets();

        app.MapRazorComponents<App>()
            .RequireRateLimiting(PublicWebSecurityBaseline.PublicReadRateLimitPolicy);

        return app;
    }

    private static async ValueTask<(string Css, string Version)> LoadThemeStylesheet(HttpContext context)
    {
        var brandingApi = context.RequestServices.GetRequiredService<IBrandingApiClient>();
        var theme = PublicBranding.Theme(await PublicBranding.Load(brandingApi, context.RequestAborted));
        return SiteThemeStylesheet.RenderVersioned(theme);
    }

    private static async Task<IResult> GetSitemap(
        HttpContext httpContext,
        IOptions<CanonicalOriginOptions> sitemapOptions,
        IPublicCatalogApiClient catalogApi,
        CancellationToken ct)
    {
        PublicWebHttpCache.SetNoStore(httpContext);
        var cultureCount = PublicSiteCultures.Supported.Cultures.Count;
        var tourLimit = (SitemapXmlSerializer.MaximumUrlCount / cultureCount) - StaticPagePaths.Length;
        PublishedTourSitemapEntryDto[] tours;
        try
        {
            var outcome = await catalogApi.GetPublishedTourSitemapEntries(tourLimit, ct);
            if (outcome is not { Kind: SharedKernel.HttpClients.HttpOutcomeKind.Succeeded, Value: { } publishedTours })
            {
                PublicWebHttpCache.SetServiceUnavailableNoStore(httpContext);
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }

            tours = publishedTours;
        }
        catch (HttpRequestException)
        {
            PublicWebHttpCache.SetServiceUnavailableNoStore(httpContext);
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            PublicWebHttpCache.SetServiceUnavailableNoStore(httpContext);
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        var links = new PublicSiteLinks(sitemapOptions.Value);
        var urls = StaticPagePaths
            .SelectMany(path => links.SitemapEntries(path))
            .Concat(tours
                .OfType<PublishedTourSitemapEntryDto>()
                .Where(tour => Slug.IsCanonical(tour.Slug))
                .Take(tourLimit)
                .SelectMany(tour => links.SitemapEntries($"/group-bike-tours/{tour.Slug}", tour.UpdatedAt)));

        var sitemap = await SitemapXmlSerializer.Serialize(urls, ct);
        return Results.File(sitemap, SitemapXmlSerializer.ContentType);
    }

    private static async Task<IResult> GetPublicMedia(
        Guid id,
        int width,
        string format,
        IPublicCatalogApiClient catalogApi,
        ILoggerFactory loggerFactory,
        HttpContext httpContext,
        CancellationToken ct) =>
        await ServeImage(
            httpContext,
            loggerFactory,
            nameof(IPublicCatalogApiClient.GetPublicMedia),
            () => catalogApi.GetPublicMedia(id, width, format, ct),
            media =>
            {
                PublicWebHttpCache.SetNoStore(httpContext);
                httpContext.Response.RegisterForDisposeAsync(media);
                return Results.Stream(media.Content, media.ContentType, enableRangeProcessing: false);
            },
            ct);

    private static async Task<IResult> GetBrandLogo(
        string sha256,
        PublicBrandLogoClient logos,
        ILoggerFactory loggerFactory,
        HttpContext httpContext,
        CancellationToken ct) =>
        await ServeImage(
            httpContext,
            loggerFactory,
            nameof(GetBrandLogo),
            () => PublicBrandLogoClient.IsContentHash(sha256) ? logos.Get(sha256, ct) : Task.FromResult<byte[]?>(null),
            logo =>
            {
                HttpCacheHeaders.SetImmutable(httpContext);
                return Results.Bytes(logo, PublicBrandLogoClient.ContentType, entityTag: new EntityTagHeaderValue($"\"{sha256}\""));
            },
            ct);

    /// <summary>Reads an image from Catalog and serves it; a missing image is 404 and an unreachable Catalog is 503, neither of them stored.</summary>
    private static async Task<IResult> ServeImage<TImage>(
        HttpContext httpContext,
        ILoggerFactory loggerFactory,
        string operation,
        Func<Task<TImage?>> read,
        Func<TImage, IResult> serve,
        CancellationToken ct)
        where TImage : class
    {
        TImage? image;
        try
        {
            image = await read();
        }
        catch (Exception exception) when (exception is HttpRequestException or BrokenCircuitException)
        {
            loggerFactory.CreateLogger(typeof(PublicWebEndpoints)).CatalogRequestFailed(
                operation, exception.GetType().Name, (exception as HttpRequestException)?.HttpRequestError ?? HttpRequestError.Unknown);
            PublicWebHttpCache.SetServiceUnavailableNoStore(httpContext);
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
        catch (Exception exception) when (exception is TimeoutRejectedException
            || (exception is OperationCanceledException && !ct.IsCancellationRequested))
        {
            loggerFactory.CreateLogger(typeof(PublicWebEndpoints)).CatalogRequestCanceled(operation, exception.GetType().Name);
            PublicWebHttpCache.SetServiceUnavailableNoStore(httpContext);
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        if (image is null)
        {
            PublicWebHttpCache.SetNoStore(httpContext);
            return Results.NotFound();
        }

        httpContext.Response.Headers.XContentTypeOptions = "nosniff";
        return serve(image);
    }
}
