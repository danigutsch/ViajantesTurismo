using Microsoft.AspNetCore.TestHost;
using ViajantesTurismo.Catalog.Application.Gallery;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Gallery;

/// <summary>Hosts the Catalog API with a stub Gallery query, an optional recording audit and one client.</summary>
internal sealed class GalleryOperationsHost : IAsyncDisposable
{
    private readonly WebApplicationFactory<CatalogApiMarker> _baseline;
    private readonly WebApplicationFactory<CatalogApiMarker> _factory;

    private GalleryOperationsHost(
        WebApplicationFactory<CatalogApiMarker> baseline, WebApplicationFactory<CatalogApiMarker> factory)
    {
        _baseline = baseline;
        _factory = factory;
        Client = factory.CreateClient();
    }

    /// <summary>Gets the client, anonymous unless a role was supplied.</summary>
    public HttpClient Client
    {
        get;
    }

    /// <summary>Creates a host whose Gallery query is the stub, with a client that sends no credentials.</summary>
    public static GalleryOperationsHost Anonymous(StubCatalogGalleryOperationsQuery query) =>
        Anonymous(query, audit: null);

    /// <summary>Creates a host whose Gallery query and access audit are the supplied doubles, with a client that sends no credentials.</summary>
    public static GalleryOperationsHost Anonymous(StubCatalogGalleryOperationsQuery query, IGalleryOperationsAccessAudit? audit)
    {
        var baseline = CatalogApiTestHost.CreateAnonymous();
        var factory = baseline.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<ICatalogGalleryOperationsQuery>(query);
            if (audit is not null)
            {
                services.AddSingleton(audit);
            }
        }));
        return new GalleryOperationsHost(baseline, factory);
    }

    /// <summary>Creates a host whose client has the role, or no credentials when the role is null.</summary>
    public static GalleryOperationsHost SignedInAs(StubCatalogGalleryOperationsQuery query, string? role) =>
        SignedInAs(query, role, audit: null);

    /// <summary>Creates a host with the access audit whose client has the role, or no credentials when the role is null.</summary>
    public static GalleryOperationsHost SignedInAs(StubCatalogGalleryOperationsQuery query, string? role, IGalleryOperationsAccessAudit? audit)
    {
        var host = Anonymous(query, audit);
        if (role is not null)
        {
            CatalogApiTestHost.ConfigureAuthenticatedClient(host.Client, role);
        }

        return host;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _factory.DisposeAsync();
        await _baseline.DisposeAsync();
    }
}
