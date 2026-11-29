using Microsoft.AspNetCore.TestHost;
using ViajantesTurismo.Catalog.Api;
using ViajantesTurismo.Catalog.Application.Gallery;

namespace ViajantesTurismo.Catalog.ApiServiceTests.Gallery;

/// <summary>Hosts the Catalog API with a stub Gallery query and a recording audit for an authenticated Admin.</summary>
internal sealed class GalleryOperationsAuditHost : IAsyncDisposable
{
    private readonly WebApplicationFactory<CatalogApiHostEntryPoint> _baseline;
    private readonly WebApplicationFactory<CatalogApiHostEntryPoint> _factory;

    private GalleryOperationsAuditHost(
        WebApplicationFactory<CatalogApiHostEntryPoint> baseline, WebApplicationFactory<CatalogApiHostEntryPoint> factory)
    {
        _baseline = baseline;
        _factory = factory;
        Client = factory.CreateClient();
        CatalogApiTestHost.ConfigureAuthenticatedClient(Client, "Admin");
    }

    /// <summary>Gets the client authenticated as the sole Admin.</summary>
    public HttpClient Client
    {
        get;
    }

    /// <summary>Creates a host whose Gallery query and audit are the supplied doubles.</summary>
    public static GalleryOperationsAuditHost CreateAdmin(StubCatalogGalleryOperationsQuery query, TestGalleryOperationsAccessAudit audit)
    {
        var baseline = CatalogApiTestHost.CreateAnonymous();
        var factory = baseline.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<ICatalogGalleryOperationsQuery>(query);
            services.AddSingleton<IGalleryOperationsAccessAudit>(audit);
        }));
        return new GalleryOperationsAuditHost(baseline, factory);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _factory.DisposeAsync();
        await _baseline.DisposeAsync();
    }
}
