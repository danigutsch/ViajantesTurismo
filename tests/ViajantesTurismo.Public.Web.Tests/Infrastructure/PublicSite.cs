using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using ViajantesTurismo.Resources;
using ViajantesTurismo.Public.Web.Components;
using ViajantesTurismo.Public.Web.Tests.Branding;

namespace ViajantesTurismo.Public.Web.Tests.Infrastructure;

/// <summary>A running public site with its browser-like client, in a named starting state.</summary>
internal sealed class PublicSite : IAsyncDisposable
{
    private const string PublicOrigin = "https://public.example.test";

    private readonly WebApplicationFactory<App> _factory;
    private readonly WebApplicationFactory<App>? _root;
    private readonly WebApplicationFactoryClientOptions _clientOptions = new();
    private HttpClient? _client;

    private PublicSite(WebApplicationFactory<App> factory, WebApplicationFactory<App>? root = null)
    {
        _factory = factory;
        _root = root;
    }

    /// <summary>The hosted application, for tests about how it starts.</summary>
    public WebApplicationFactory<App> Factory => _factory;

    /// <summary>The client that talks to the site.</summary>
    public HttpClient Client => _client ??= _factory.CreateClient(_clientOptions);

    /// <summary>Starts the site; anything not supplied is an empty fake.</summary>
    public static PublicSite Start(
        IPublicCatalogApiClient? catalog = null,
        IBrandingApiClient? branding = null,
        string? canonicalOrigin = null,
        ILoggerProvider? logs = null,
        IReadOnlyDictionary<string, string?>? configuration = null)
        => new(PublicWebTestHost.CreateFactory(catalog, branding, canonicalOrigin: canonicalOrigin, configuration: configuration, loggerProvider: logs));

    /// <summary>Starts the site in Production with the public canonical origin and an empty catalog.</summary>
    public static PublicSite InProduction(IReadOnlyDictionary<string, string?>? configuration = null)
        => new(PublicWebTestHost.CreateFactory(environment: "Production", canonicalOrigin: PublicOrigin, configuration: configuration));

    /// <summary>Starts the site with the maintenance switch on, reached over HTTPS.</summary>
    public static PublicSite InMaintenance()
    {
        var site = Start(configuration: new Dictionary<string, string?> { [HttpMaintenanceConfiguration.EnabledKey] = "true" });
        site.OverHttps();
        return site;
    }

    /// <summary>Starts the site with the given branding saved.</summary>
    public static PublicSite Branded(BrandingSettingsDto branding)
    {
        var brandingApi = new FakeBrandingApiClient();
        brandingApi.SetBranding(branding);
        return Start(branding: brandingApi);
    }

    /// <summary>Starts the site so that stored brand logos are read through <paramref name="upstream"/>.</summary>
    public static PublicSite ServingLogoFrom(DelegateHttpMessageHandler upstream)
    {
        var root = PublicWebTestHost.CreateFactory();
        return new PublicSite(PublicBrandLogoUpstream.Use(root, upstream), root);
    }

    /// <summary>Makes the client report redirects instead of following them. Call before the first request.</summary>
    public void WithoutFollowingRedirects()
    {
        _clientOptions.AllowAutoRedirect = false;
    }

    /// <summary>Makes the client use HTTPS. Call before the first request.</summary>
    public void OverHttps()
    {
        _clientOptions.BaseAddress = new Uri("https://testserver");
    }

    /// <summary>Requests a relative address and reads the whole answer.</summary>
    public async Task<SitePage> Get(string path, CancellationToken? cancellationToken = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        return await Send(request, cancellationToken);
    }

    /// <summary>Requests a relative address while claiming to be <paramref name="host"/>.</summary>
    public async Task<SitePage> GetAsHost(string path, string host)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        request.Headers.Host = host;
        return await Send(request);
    }

    /// <summary>Sends a prepared request and reads the whole answer.</summary>
    public async Task<SitePage> Send(HttpRequestMessage request, CancellationToken? cancellationToken = null)
    {
        var ct = cancellationToken ?? TestContext.Current.CancellationToken;
        var response = await Client.SendAsync(request, ct);
        return new SitePage(response, await response.Content.ReadAsStringAsync(ct));
    }

    /// <summary>Requests <paramref name="path"/> over plain HTTP from <paramref name="connection"/>, claiming the visitor used HTTPS.</summary>
    public async Task<SitePage> GetForwardedFromHttps(string path, IPAddress connection)
    {
        using var client = new HttpClient(_factory.Server.CreateHandler(context => context.Connection.RemoteIpAddress = connection))
        {
            BaseAddress = new Uri("http://localhost")
        };
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        request.Headers.Add("X-Forwarded-Proto", "https");
        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        return new SitePage(response, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>Returns the text of a successful answer; fails when the status is not successful.</summary>
    public async Task<string> Read(string path)
        => await Client.GetStringAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _client?.Dispose();
        await _factory.DisposeAsync();
        if (_root is not null)
        {
            await _root.DisposeAsync();
        }
    }
}
