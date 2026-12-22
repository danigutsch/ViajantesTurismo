using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests;

/// <summary>A started management web host whose Gallery operations client talks to an in-memory Catalog.</summary>
internal sealed class GalleryDiagnosticsSite : IDisposable
{
    private readonly HttpClient _catalog;
    private readonly IHost _host;

    private GalleryDiagnosticsSite(HttpClient catalog, IHost host)
    {
        _catalog = catalog;
        _host = host;
        Browser = host.GetTestClient();
    }

    /// <summary>The caller's client; an administrator until a test sets another role.</summary>
    public HttpClient Browser
    {
        get;
    }

    /// <summary>Starts the host over <paramref name="catalog" />, which the site disposes.</summary>
    public static async Task<GalleryDiagnosticsSite> Over(HttpMessageHandler catalog, CancellationToken ct)
    {
        var client = new HttpClient(catalog) { BaseAddress = new Uri("https://catalog.example.test") };
        var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(
            ct, galleryOperationsApi: new CatalogGalleryOperationsApiClient(client));
        return new GalleryDiagnosticsSite(client, host);
    }

    /// <summary>Requests the diagnostics download of one placement.</summary>
    public async Task<HttpResponseMessage> Download(Guid tourId, CancellationToken ct, long sequence = 7) =>
        await Browser.GetAsync(
            new Uri(FormattableString.Invariant($"/operations/gallery/{tourId:D}/placements/{sequence}/diagnostics"), UriKind.Relative), ct);

    /// <inheritdoc />
    public void Dispose()
    {
        Browser.Dispose();
        _host.Dispose();
        _catalog.Dispose();
    }
}
