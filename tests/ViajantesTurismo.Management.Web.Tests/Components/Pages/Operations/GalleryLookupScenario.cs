using System.Net;
using Microsoft.AspNetCore.Components;
using SharedKernel.Testing.Http;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>Registers the real Gallery operations client over an in-memory transport.</summary>
internal sealed class GalleryLookupScenario : IDisposable
{
    private readonly BunitContext _context;
    private readonly HttpClient _client;

    /// <summary>Registers the client over <paramref name="transport" />, which the scenario disposes.</summary>
    public GalleryLookupScenario(BunitContext context, HttpMessageHandler transport)
    {
        _context = context;
        _client = new HttpClient(transport) { BaseAddress = new Uri("https://catalog.example.test") };
        context.Services.AddSingleton<ICatalogGalleryOperationsApiClient>(new CatalogGalleryOperationsApiClient(_client));
    }

    /// <summary>Every lookup succeeds with the same placement document.</summary>
    public static GalleryLookupScenario Answering(BunitContext context, string body) =>
        new(context, new RecordingHttpMessageHandler(_ => HttpResponseFactory.Json(body, HttpStatusCode.OK)));

    /// <summary>Renders the page with a tour and placement sequence entered but not yet looked up.</summary>
    public async Task<IRenderedComponent<GalleryPlacementOperations>> OpenSelecting(Guid tourId, string sequence = "7")
    {
        var page = _context.Render<GalleryPlacementOperations>();
        await page.Select(tourId.ToString("D"), sequence);
        return page;
    }

    /// <summary>Renders the page with an original wake event ID entered but not yet looked up.</summary>
    public async Task<IRenderedComponent<GalleryPlacementOperations>> OpenEnteringWake(string wakeEventId)
    {
        var page = _context.Render<GalleryPlacementOperations>();
        await page.Find("#gallery-original-wake-event").ChangeAsync(new ChangeEventArgs { Value = wakeEventId });
        return page;
    }

    /// <inheritdoc />
    public void Dispose() => _client.Dispose();
}
