using System.Diagnostics.Metrics;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using SharedKernel.Branding.AspNetCore;
using SharedKernel.MalwareScanning;
using SharedKernel.Testing.Metrics;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>Hosts the Branding routes in Catalog.Api with in-memory Branding settings.</summary>
internal static class BrandingApiTestHost
{
    private const string Audience = "branding-api";
    private const string AdministratorRole = "Admin";
    private const string UntrustedIssuer = "https://untrusted.test";
    private const string WrongAudience = "wrong-audience";

    /// <summary>Records measurements from this test host's meter factory.</summary>
    internal static MeterCollector RecordMetrics(WebApplicationFactory<CatalogApiMarker> factory) =>
        MeterCollector.Attach(factory.Services.GetRequiredService<IMeterFactory>());

    /// <summary>Reads the requests one visitor may make per minute on public Branding reads.</summary>
    internal static int PublicReadPermitLimit(WebApplicationFactory<CatalogApiMarker> factory) =>
        factory.Services.GetRequiredService<BrandingEndpointOptions>().PublicReadPermitLimit;

    /// <summary>Reads the routed endpoints recognized by the Catalog host.</summary>
    internal static IEnumerable<RouteEndpoint> ReadRoutes(WebApplicationFactory<CatalogApiMarker> factory) =>
        factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>();

    /// <summary>Creates an authenticated host for the optional environment with empty in-memory Branding settings.</summary>
    public static WebApplicationFactory<CatalogApiMarker> Create(string? environment = null) =>
        Create(environment, null, authenticateClient: true);

    /// <summary>Creates an authenticated host using the given Branding settings store.</summary>
    public static WebApplicationFactory<CatalogApiMarker> Create(TestBrandingSettingsStore store) =>
        Create(null, store, authenticateClient: true);

    /// <summary>Creates an anonymous host using the given Branding settings store.</summary>
    public static WebApplicationFactory<CatalogApiMarker> CreateAnonymous(TestBrandingSettingsStore store) =>
        Create(null, store, authenticateClient: false);

    /// <summary>Creates an anonymous host with seeded Branding settings.</summary>
    public static WebApplicationFactory<CatalogApiMarker> CreateAnonymous() =>
        Create(null, TestBrandingSettingsStore.Seeded(), authenticateClient: false);

    /// <summary>Gives an existing Catalog test host in-memory Branding settings.</summary>
    public static WebApplicationFactory<CatalogApiMarker> WithBranding(
        WebApplicationFactory<CatalogApiMarker> catalog,
        TestBrandingSettingsStore store)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(store);

        return catalog.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<IBrandingSettingsStore>(store));
            services.Replace(ServiceDescriptor.Singleton<IBrandingSettingsRevisionStore>(store));
        }));
    }

    /// <summary>Replaces the malware scanner of an existing Branding test host.</summary>
    public static WebApplicationFactory<CatalogApiMarker> WithMalwareScanner(
        WebApplicationFactory<CatalogApiMarker> factory,
        IMalwareScanner scanner)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(scanner);

        return factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Replace(ServiceDescriptor.Singleton(scanner))));
    }

    /// <summary>Configures the client with a token for the Branding audience and the given role.</summary>
    public static void ConfigureAuthenticatedClient(HttpClient client, string role) =>
        ApiTestAuthentication.ConfigureAuthenticatedClient(client, Audience, role);

    /// <summary>Configures the client with a token from an untrusted issuer.</summary>
    public static void ConfigureClientWithUntrustedIssuer(HttpClient client) =>
        ApiTestAuthentication.ConfigureClient(client, Audience, UntrustedIssuer, AdministratorRole);

    /// <summary>Configures the client with an administrator token for the wrong audience.</summary>
    public static void ConfigureClientWithWrongAudience(HttpClient client) =>
        ApiTestAuthentication.ConfigureAuthenticatedClient(client, WrongAudience, AdministratorRole);

    /// <summary>Verifies the services needed by the mapped mutation endpoints resolve from the host.</summary>
    public static void VerifyMappedMutationDependencies(WebApplicationFactory<CatalogApiMarker> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);

        using var scope = factory.Services.CreateScope();
        _ = scope.ServiceProvider.GetRequiredService<IBrandingSettingsStore>();
        _ = scope.ServiceProvider.GetRequiredService<IOutputCacheStore>();
    }

    private static WebApplicationFactory<CatalogApiMarker> Create(
        string? environment,
        TestBrandingSettingsStore? store,
        bool authenticateClient) =>
        WithBranding(
            authenticateClient ? CatalogApiTestHost.CreateForBranding(environment) : CatalogApiTestHost.CreateAnonymous(),
            store ?? new TestBrandingSettingsStore());
}
