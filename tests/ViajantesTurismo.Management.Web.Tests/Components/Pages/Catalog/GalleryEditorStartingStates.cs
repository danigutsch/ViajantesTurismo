using System.Net;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using SharedKernel.Blazor;
using SharedKernel.HttpClients;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Named starting states of the gallery editor.</summary>
internal static class GalleryEditorStartingStates
{
    /// <summary>Registers what the interactive editor needs, over <paramref name="catalog" />.</summary>
    public static void UseGalleryEditor(this BunitContext context, FakeGalleryEditorApiClient catalog)
    {
        context.RegisterEditorServices(catalog);
        context.SetRendererInfo(new RendererInfo("Server", true));
    }

    /// <summary>Registers the editor over <paramref name="catalog" /> with the media preview route, so that photo previews have an address.</summary>
    public static void UseGalleryEditorWithPreviews(this BunitContext context, FakeGalleryEditorApiClient catalog)
    {
        context.RegisterEditorServices(catalog);
        context.Services.AddSingleton<EndpointDataSource>(new DefaultEndpointDataSource(
            new RouteEndpoint(_ => Task.CompletedTask,
                RoutePatternFactory.Parse("/catalog/media/images/{id}/preview/{width}/{format}"), 0,
                new EndpointMetadataCollection(new EndpointNameMetadata(ManagementWebEndpoints.MediaPreviewByRenditionEndpointName)), "media")));
        context.SetRendererInfo(new RendererInfo("Server", true));
    }

    private static void RegisterEditorServices(this BunitContext context, FakeGalleryEditorApiClient catalog)
    {
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddRouting();
        context.Services.AddUiFailureReporting();
        context.Services.AddSingleton<ICatalogGalleryEditorApiClient>(catalog);
    }

    /// <summary>Makes every state read answer <paramref name="state" />, and returns it.</summary>
    public static CatalogGalleryEditorStateDto Serve(this FakeGalleryEditorApiClient catalog, CatalogGalleryEditorStateDto state)
    {
        catalog.StateHandler = _ => Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, state));
        return state;
    }

    /// <summary>Makes every state read answer an editable gallery holding <paramref name="photoIds" />, and returns it.</summary>
    public static CatalogGalleryEditorStateDto ServeGalleryOf(this FakeGalleryEditorApiClient catalog, params Guid[] photoIds) =>
        catalog.Serve(FakeGalleryEditorApiClient.EmptyState with
        {
            PhotoIds = [.. photoIds]
        });
}
