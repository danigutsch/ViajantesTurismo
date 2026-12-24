using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SharedKernel.AspNetCore.WebAnalytics;
using SharedKernel.Privacy;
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

    /// <summary>What the started site declares that it stores in the browser and sends to processors.</summary>
    public PrivacyCatalog PrivacyCatalog => _factory.Services.GetRequiredService<PrivacyCatalog>();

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

    /// <summary>Starts the site with Umami, the Google tag, the Meta Pixel and both conversion targets configured, reached over HTTPS.</summary>
    /// <param name="umami">Answers the page views sent to Umami; without it they go nowhere.</param>
    /// <param name="catalog">The catalog; an empty fake when not supplied.</param>
    public static PublicSite WithEveryTracker(HttpMessageHandler? umami = null, IPublicCatalogApiClient? catalog = null)
        => WithTrackers(PrivacyTestConfiguration.EveryTracker, umami, catalog);

    /// <summary>Starts the site with Umami as its only feature that needs consent, reached over HTTPS.</summary>
    /// <param name="umami">Answers the page views sent to Umami; without it they go nowhere.</param>
    public static PublicSite WithUmamiOnly(HttpMessageHandler? umami = null)
        => WithTrackers(PrivacyTestConfiguration.UmamiOnly, umami);

    /// <summary>Starts the site with the server-side conversion targets and no browser tag, reached over HTTPS.</summary>
    public static PublicSite WithConversionsOnly()
        => WithTrackers(PrivacyTestConfiguration.ConversionsOnly);

    private static PublicSite WithTrackers(
        IReadOnlyDictionary<string, string?> configuration,
        HttpMessageHandler? umami = null,
        IPublicCatalogApiClient? catalog = null)
    {
        var root = PublicWebTestHost.CreateFactory(catalog, configuration: configuration);
        var site = umami is null
            ? new PublicSite(root)
            : new PublicSite(
                root.WithWebHostBuilder(builder => builder.ConfigureServices(services => services
                    .AddHttpClient(UmamiPageViewBuilderExtensions.HttpClientName)
                    .ConfigurePrimaryHttpMessageHandler(() => umami))),
                root);
        site.OverHttps();
        return site;
    }

    /// <summary>Starts the site with a complete operator profile that has Portuguese texts.</summary>
    public static PublicSite WithOperatorProfile()
    {
        var root = PublicWebTestHost.CreateFactory(configuration: PrivacyTestConfiguration.OperatorProfile);
        // WORKAROUND: the test factory passes host settings as command-line arguments and gives each parent key a blank value, which
        // the operator profile refuses as an override; application configuration keeps the keys as they are.
        return new PublicSite(
            root.WithWebHostBuilder(static builder => builder.ConfigureAppConfiguration(static (_, configuration) =>
                configuration.AddInMemoryCollection(PrivacyTestConfiguration.PortugueseOperatorProfile))),
            root);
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

    /// <summary>Makes every request name a browser, as page-view analytics requires.</summary>
    public void AsABrowser()
    {
        Client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (public-web-tests)");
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

    /// <summary>Decides about consent with the banner or the preferences form on <paramref name="path"/> and returns the page the site sends the visitor back to.</summary>
    /// <param name="path">The page that shows the form.</param>
    /// <param name="decision"><c>accept</c> or <c>reject</c>.</param>
    public async Task<SitePage> Decide(string path, string decision)
    {
        using var asked = await Get(path);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/consent/" + decision, UriKind.Relative))
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = ConsentBannerForm.AntiforgeryToken(asked.Text),
                ["returnUrl"] = path
            })
        };
        return await Send(request);
    }

    /// <summary>Presses the button of the language switcher on <paramref name="path"/> that chooses <paramref name="language"/>.</summary>
    /// <param name="path">The page that shows the switcher.</param>
    /// <param name="language">The page language of the button, such as <c>pt-BR</c>.</param>
    /// <param name="fetchSite">The <c>Sec-Fetch-Site</c> value the browser sends.</param>
    public async Task<SitePage> ChooseLanguage(string path, string language, string fetchSite = "same-origin")
    {
        using var shown = await Get(path);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(LanguageButton.Address(shown.Text, language), UriKind.Relative));
        request.Headers.Add("Sec-Fetch-Site", fetchSite);
        return await Send(request);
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
