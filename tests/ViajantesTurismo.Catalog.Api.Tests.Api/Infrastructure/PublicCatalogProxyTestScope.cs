using SharedKernel.AspNetCore.RateLimiting;
using SharedKernel.Testing.ObjectStorage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Http.Resilience;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Public.Web.Components;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>Hosts Catalog and Public.Web frontends in memory to test the public catalog proxy.</summary>
internal sealed class PublicCatalogProxyTestScope : IAsyncDisposable
{
    private readonly TestCatalogTourReadModelStore tours = new();
    private readonly TestPublicMediaImageStore media = new();
    private readonly InMemoryObjectStore objects = MediaObjectStoreTestFactory.Create();
    private readonly TestPhotoCreditStore credits = new();
    private readonly WebApplicationFactory<CatalogApiMarker> catalogRoot;
    private readonly WebApplicationFactory<CatalogApiMarker> catalog;
    private readonly List<WebApplicationFactory<App>> frontends = [];
    private readonly List<WebApplicationFactory<CatalogApiMarker>> catalogReplicas = [];
    private readonly List<HttpClient> clients = [];
    private readonly bool sensitiveCircuitBreaker;
    private readonly IReadOnlyDictionary<string, string?>? frontendConfiguration;
    private readonly ISharedFixedWindowStore? sharedQuota;
    private int catalogRequestCount;

    /// <summary>
    /// Creates the Catalog host, optionally with a sensitive circuit breaker, extra configuration and a quota store that every
    /// frontend and Catalog replica shares, as replicas share Redis.
    /// </summary>
    public PublicCatalogProxyTestScope(
        bool sensitiveCircuitBreaker = false,
        IReadOnlyDictionary<string, string?>? frontendConfiguration = null,
        IReadOnlyDictionary<string, string?>? catalogConfiguration = null,
        ISharedFixedWindowStore? sharedQuota = null)
    {
        this.sensitiveCircuitBreaker = sensitiveCircuitBreaker;
        this.frontendConfiguration = frontendConfiguration;
        this.sharedQuota = sharedQuota;
        catalogRoot = CatalogApiTestHost.Create(tours, media, objects, credits);
        // WHY: Catalog co-hosts the Branding routes Public.Web reads; give them settings without a database.
        var withBranding = BrandingApiTestHost.WithBranding(catalogRoot, TestBrandingSettingsStore.Seeded());
        catalog = withBranding.WithWebHostBuilder(builder =>
        {
            if (catalogConfiguration is not null)
            {
                builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(catalogConfiguration));
            }

            if (sharedQuota is not null)
            {
                builder.ConfigureServices(services => services.AddSingleton(sharedQuota));
            }
        });
        catalogReplicas.Add(catalog);
    }

    /// <summary>Returns a route to a frontend media image that no store knows, different on every call.</summary>
    public static Uri UnknownMediaRoute() => new($"/catalog/media/{Guid.NewGuid()}/320/webp", UriKind.Relative);

    /// <summary>
    /// Spends one visitor's whole public read allowance on unknown media routes, the first half through one frontend and the
    /// second half through the other.
    /// </summary>
    public static async Task SpendMediaAllowance(HttpClient firstFrontend, HttpClient secondFrontend, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(firstFrontend);
        ArgumentNullException.ThrowIfNull(secondFrontend);
        for (var requestNumber = 0; requestNumber < CatalogSecurityBaseline.PublicReadPermitLimit; requestNumber++)
        {
            var frontend = requestNumber < CatalogSecurityBaseline.PublicReadPermitLimit / 2 ? firstFrontend : secondFrontend;
            using var response = await frontend.GetAsync(UnknownMediaRoute(), ct);
        }
    }

    /// <summary>Number of requests that reached the Catalog host.</summary>
    public int CatalogRequestCount => Volatile.Read(ref catalogRequestCount);

    /// <summary>Creates a client for the given frontend replica with the given remote IP address.</summary>
    public HttpClient CreateVisitor(IPAddress address, int frontendReplica = 0)
    {
        ArgumentNullException.ThrowIfNull(address);
        ArgumentOutOfRangeException.ThrowIfNegative(frontendReplica);
        while (frontends.Count <= frontendReplica)
        {
            frontends.Add(CreateFrontend());
        }

        var visitor = new HttpClient(frontends[frontendReplica].Server.CreateHandler(
            context => context.Connection.RemoteIpAddress = address))
        {
            BaseAddress = new Uri("https://public.test")
        };
        clients.Add(visitor);
        return visitor;
    }

    /// <summary>Creates a client that calls the given Catalog replica directly from the given IP address.</summary>
    /// <remarks>Every replica reads the same stores, as replicas read one database.</remarks>
    public HttpClient CreateDirectCatalogCaller(IPAddress address, int catalogReplica = 0)
    {
        ArgumentNullException.ThrowIfNull(address);
        ArgumentOutOfRangeException.ThrowIfNegative(catalogReplica);
        while (catalogReplicas.Count <= catalogReplica)
        {
            catalogReplicas.Add(catalog.WithWebHostBuilder(static _ => { }));
        }

        var caller = new HttpClient(CreateCatalogHandler(address, catalogReplicas[catalogReplica]))
        {
            BaseAddress = new Uri("http://catalog.test")
        };
        clients.Add(caller);
        return caller;
    }

    /// <summary>Seeds a published tour with the given number of ready images and returns their ids.</summary>
    public async Task<IReadOnlyList<Guid>> SeedPublishedGallery(int imageCount, CancellationToken ct)
    {
        var tourId = Guid.CreateVersion7();
        await tours.UpsertDraft(
            new CatalogTourDraftReadModel(
                tourId, Guid.CreateVersion7(), "TOUR-2026", "A full gallery", "quota-gallery", true, 1,
                TimeProvider.System.GetUtcNow()), ct);
        var imageIds = new List<Guid>();
        for (var imageNumber = 0; imageNumber < imageCount; imageNumber++)
        {
            var image = PublicMediaImageTestFactory.CreateReadyImage(
                tourId, $"gallery/source-{imageNumber}.jpg", $"gallery/image-{imageNumber}-640.jpg", "sha256:gallery",
                $"Gallery image {imageNumber}");
            await media.Upsert(image, GalleryEditPermit.Unrestricted, ct);
            objects.Seed($"gallery/image-{imageNumber}-640.jpg", "gallery-media"u8, "image/jpeg", "sha256:gallery");
            imageIds.Add(image.Id);
        }

        await tours.PlaceGallery(tourId, imageIds, imageIds.FirstOrDefault(), ct);
        return imageIds;
    }

    /// <summary>Gets the photo credits and audit records saved through the Catalog API.</summary>
    public TestPhotoCreditStore PhotoCredits => credits;

    /// <summary>Creates a client that calls the Catalog host directly with a token for the given role.</summary>
    public HttpClient CreateCatalogCaller(string role)
    {
        var client = CreateDirectCatalogCaller(IPAddress.Loopback);
        CatalogApiTestHost.ConfigureAuthenticatedClient(client, role);
        return client;
    }

    /// <summary>Seeds a published album with one ready photo and its reviewed English text.</summary>
    public async Task<Guid> SeedCreditedGalleryPhoto(string slug, string caption, CancellationToken ct)
    {
        var tourId = Guid.CreateVersion7();
        await tours.UpsertDraft(new CatalogTourDraftReadModel(
            tourId, Guid.CreateVersion7(), "CREDIT-2026", "Rights fixture", slug, true, 1,
            TimeProvider.System.GetUtcNow()), ct);

        var image = PublicMediaImage.Create(new PublicMediaImageMetadata
        {
            Id = Guid.CreateVersion7(),
            SourceObjectKey = "gallery/credit-source.jpg",
            Checksum = "sha256:credit-fixture",
            ContentType = "image/jpeg",
            FileSizeBytes = 2048,
            Dimensions = new MediaImageDimensions(1200, 800),
            ProcessingStatus = MediaImageProcessingStatus.Ready,
            AltText = "Reviewed gallery photo",
            Caption = caption
        }, [new MediaImageResponsiveVariant("gallery/credit-640.jpg", 640, 427, "image/jpeg", 1024)], [],
            [new MediaImageTourLink(tourId)]).Value;
        await media.Upsert(image, GalleryEditPermit.Unrestricted, ct);
        await tours.PlaceGallery(tourId, [image.Id], image.Id, ct);
        return image.Id;
    }

    /// <summary>Disposes the clients, the frontends and the Catalog host.</summary>
    public async ValueTask DisposeAsync()
    {
        foreach (var client in clients)
        {
            client.Dispose();
        }

        foreach (var frontend in frontends)
        {
            await frontend.DisposeAsync();
        }

        foreach (var replica in catalogReplicas.Skip(1))
        {
            await replica.DisposeAsync();
        }

        await catalog.DisposeAsync();
        await catalogRoot.DisposeAsync();
    }

    private WebApplicationFactory<App> CreateFrontend()
    {
        var configuration = frontendConfiguration?.ToDictionary(static pair => pair.Key, static pair => pair.Value) ?? [];
        configuration["PublicWeb:Sitemap:CanonicalOrigin"] = "https://public.test";

        return WebApplicationTestHost.Create<App>(
            "Development",
            services =>
            {
                services.AddHttpClient<IPublicCatalogApiClient, PublicCatalogApiClient>(
                        client => client.BaseAddress = new Uri("http://catalog.test"))
                    .ConfigurePrimaryHttpMessageHandler(() => CreateCatalogHandler(IPAddress.Loopback));
                services.AddHttpClient<IBrandingApiClient, BrandingApiClient>(
                        client => client.BaseAddress = new Uri("http://catalog.test"))
                    .ConfigurePrimaryHttpMessageHandler(() => CreateCatalogHandler(IPAddress.Loopback));
                if (sharedQuota is not null)
                {
                    services.AddSingleton(sharedQuota);
                }

                services.ConfigureAll<HttpStandardResilienceOptions>(options =>
                {
                    // WHY: keeps the real retry predicates and circuit breaker without wall-clock retry delays.
                    options.Retry.Delay = TimeSpan.Zero;
                    options.Retry.UseJitter = false;
                    if (sensitiveCircuitBreaker)
                    {
                        options.CircuitBreaker.MinimumThroughput = 2;
                    }
                });
            },
            configuration: configuration);
    }

    private HttpMessageHandler CreateCatalogHandler(IPAddress peerAddress) => CreateCatalogHandler(peerAddress, catalog);

    private HttpMessageHandler CreateCatalogHandler(IPAddress peerAddress, WebApplicationFactory<CatalogApiMarker> replica)
    {
        return replica.Server.CreateHandler(context =>
        {
            Interlocked.Increment(ref catalogRequestCount);
            context.Connection.RemoteIpAddress = peerAddress;
        });
    }
}
