using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SharedKernel.AspNetCore.Seo;
using SharedKernel.Blazor.Site;
using ViajantesTurismo.Public.Web.Components.Shared;

namespace ViajantesTurismo.Public.Web.Tests.Components.Shared;

/// <summary>Provides routing and images for public media component tests.</summary>
internal static class PublicMediaComponentTestsHelpers
{
    /// <summary>Registers the public site's named media route for link generation.</summary>
    public static void AddMediaRoutes(IServiceCollection services)
    {
        services.AddRouting();
        services.AddSingleton<EndpointDataSource>(new DefaultEndpointDataSource(
            new RouteEndpoint(_ => Task.CompletedTask,
                RoutePatternFactory.Parse("/catalog/media/{id}/{width}/{format}"), 0,
                new EndpointMetadataCollection(new EndpointNameMetadata(PublicWebEndpoints.PublicMediaByRenditionEndpointName)), "media")));
    }

    /// <summary>Maps catalog images to the gallery images of <c>ImageGrid</c> with the test's link generator.</summary>
    public static IReadOnlyList<GalleryImage> Gallery(IServiceProvider services, IEnumerable<CatalogTourImageDto> images) =>
        TourImageRenditions.Gallery(services.GetRequiredService<LinkGenerator>(), images);

    /// <summary>Builds the local media address of a rendition with the test's link generator.</summary>
    public static string Path(IServiceProvider services, Guid imageId, CatalogMediaImageVariantDto variant) =>
        TourImageRenditions.Path(services.GetRequiredService<LinkGenerator>(), imageId, variant);

    /// <summary>Registers what a public page needs to render outside a request: media routes, a canonical origin and the catalog.</summary>
    public static void AddPageServices(IServiceCollection services, IPublicCatalogApiClient catalog)
    {
        AddMediaRoutes(services);
        services.AddSingleton(Options.Create(new CanonicalOriginOptions { Origin = "https://public.example.test" }));
        services.AddSingleton(catalog);
    }

    /// <summary>Builds a rendition address with a link generator that knows no media route.</summary>
    public static string PathWithoutMediaRoute(Guid imageId, CatalogMediaImageVariantDto variant)
    {
        using var services = new ServiceCollection().AddLogging().AddRouting().BuildServiceProvider();
        return TourImageRenditions.Path(services.GetRequiredService<LinkGenerator>(), imageId, variant);
    }
}
