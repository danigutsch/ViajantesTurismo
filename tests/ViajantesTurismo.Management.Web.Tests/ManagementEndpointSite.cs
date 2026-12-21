using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests;

/// <summary>A started management web host with recording authentication, with one signed-in client.</summary>
internal sealed class ManagementEndpointSite : IDisposable
{
    private ManagementEndpointSite(IHost host)
    {
        Host = host;
        Client = host.GetTestClient();
    }

    /// <summary>The started host.</summary>
    public IHost Host
    {
        get;
    }

    /// <summary>The caller's client; an administrator until a test sets another role.</summary>
    public HttpClient Client
    {
        get;
    }

    /// <summary>Starts the site with no API behind it.</summary>
    public static async Task<ManagementEndpointSite> Start(CancellationToken ct) =>
        new(await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(ct));

    /// <summary>Starts the site over <paramref name="catalog" />.</summary>
    public static async Task<ManagementEndpointSite> Over(FakeCatalogToursApiClient catalog, CancellationToken ct) =>
        new(await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(ct, catalog));

    /// <summary>The preview address of one catalog image.</summary>
    public static Uri PreviewPath(Guid imageId) => new($"/catalog/media/images/{imageId}/preview/640/jpg", UriKind.Relative);

    /// <summary>Requests the preview of an image.</summary>
    public async Task<HttpResponseMessage> GetPreview(Guid imageId, CancellationToken ct) => await Client.GetAsync(PreviewPath(imageId), ct);

    /// <summary>Starts signing in, asking to return to <paramref name="returnUrl" />.</summary>
    public async Task<HttpResponseMessage> SignIn(string returnUrl, CancellationToken ct) =>
        await Client.GetAsync(new Uri($"/login?returnUrl={returnUrl}", UriKind.Relative), ct);

    /// <inheritdoc />
    public void Dispose()
    {
        Client.Dispose();
        Host.Dispose();
    }
}
