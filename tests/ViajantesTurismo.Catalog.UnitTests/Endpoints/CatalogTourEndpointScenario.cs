using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SharedKernel.EventSourcing;
using SharedKernel.ObjectStorage;
using ViajantesTurismo.Catalog.Api;
using ViajantesTurismo.Catalog.Application.PublicContent;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Domain.Tours;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.Catalog.UnitTests.Endpoints;

/// <summary>Hosts the Catalog API over in-memory stores seeded with one tour and its event stream.</summary>
internal sealed class CatalogTourEndpointScenario : IAsyncDisposable
{
    private readonly TestCatalogTourReadModelStore _tours = new();
    private readonly TestEventStore _events = new();
    private readonly CatalogTourDraftReadModel _tour;
    private readonly List<Action<IServiceCollection>> _overrides = [];
    private WebApplicationFactory<CatalogApiHostEntryPoint>? _baseline;
    private WebApplicationFactory<CatalogApiHostEntryPoint>? _host;

    private CatalogTourEndpointScenario(CatalogTourDraftReadModel tour)
    {
        _tour = tour;
        _events.SeedTour(tour);
    }

    /// <summary>Gets the seeded tour identifier.</summary>
    public Guid TourId => _tour.CatalogTourId;

    /// <summary>Gets the seeded tour's public slug.</summary>
    public string Slug => _tour.Slug;

    /// <summary>Gets the stream version of the seeded tour: 1 for a draft, 3 for a published tour.</summary>
    public long Version => _tour.StreamVersion;

    /// <summary>Object key of the rendition stored by <see cref="AddReadyImage" />.</summary>
    public const string RenditionObjectKey = "ride-640.jpg";

    /// <summary>Gets the images linked to tours on this host.</summary>
    public TestPublicMediaImageStore Images { get; } = new();

    /// <summary>Gets the media objects served by this host.</summary>
    public InMemoryObjectStore Objects { get; } = MediaObjectStoreTestFactory.Create();

    /// <summary>Gets the editable public content served by this host.</summary>
    public TestPublicContentStore PublicContent { get; } = new();

    /// <summary>Creates a scenario with a draft or published tour named Andes.</summary>
    public static async Task<CatalogTourEndpointScenario> Create(bool published, CancellationToken ct)
    {
        var revision = published ? 3 : 1;
        var tour = new CatalogTourDraftReadModel(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "andes", "Andes", "andes", published, revision, TimeProvider.System.GetUtcNow())
        {
            StreamVersion = revision,
            Summary = "Ride the Andes."
        };
        var scenario = new CatalogTourEndpointScenario(tour);
        await scenario._tours.UpsertDraft(tour, ct);
        return scenario;
    }

    /// <summary>Builds a path under the seeded tour's management resource.</summary>
    public Uri TourPath(string suffix = "") => new($"/api/v1/catalog/tours/{TourId}{suffix}", UriKind.Relative);

    /// <summary>Appends the retirement of the seeded tour to its stream and returns the new stream version.</summary>
    public async Task<long> Retire(CancellationToken ct)
    {
        var appended = await _events.Append(
            CatalogTourStreamIds.FromAdminTourId(_tour.AdminTourId),
            ExpectedStreamRevision.From(StreamRevision.From(Version)),
            [new CatalogTourRetired(_tour.AdminTourId, Guid.CreateVersion7())],
            ct);
        return appended.Single().Revision.Value;
    }

    /// <summary>Makes the next publication status projection fail after its event was committed.</summary>
    public void FailNextPublicationProjection() => _tours.FailNextPublicationProjection = true;

    /// <summary>Replaces a host service; call before the first client is created.</summary>
    public void Replace<TService>(TService implementation)
        where TService : class
    {
        if (_host is not null)
        {
            throw new InvalidOperationException("Replace host services before creating a client.");
        }

        _overrides.Add(services => services.Replace(ServiceDescriptor.Singleton(implementation)));
    }

    /// <summary>Makes the host see every authenticated caller with the given subject, or with none; call before the first client is created.</summary>
    public void AuthenticateCallersAs(string? subject)
    {
        if (_host is not null)
        {
            throw new InvalidOperationException("Change caller authentication before creating a client.");
        }

        _overrides.Add(services => CallerSubjectOverride.Apply(services, subject));
    }

    /// <summary>Makes the host's event store reject every append as a stream revision conflict.</summary>
    public void RejectAppendsAsConflicts() => Replace<IEventStore>(new ConflictingAppendEventStore(_events));

    /// <summary>Makes every presentation projection fail after its event was committed.</summary>
    public void FailPresentationProjections() =>
        Replace<ICatalogTourReadModelStore>(new PresentationProjectionFailingTourStore(_tours));

    /// <summary>Links a ready image with one stored 640 px JPEG rendition to the seeded tour.</summary>
    public async Task<PublicMediaImage> AddReadyImage(CancellationToken ct)
    {
        var image = Testing.Infrastructure.PublicMediaImageTestFactory.CreateReadyImage(
            TourId, "ride-source.jpg", RenditionObjectKey, "sha256:ride", "Riders on a mountain pass", displayOrder: 0, isCover: true);
        await Images.Upsert(image, ct);
        Objects.Seed(RenditionObjectKey, "rendition"u8, "image/jpeg", "sha256:ride");
        return image;
    }

    /// <summary>Links the given number of ready images to the seeded tour, none of them the cover.</summary>
    public async Task AddReadyImages(int count, CancellationToken ct)
    {
        for (var order = 0; order < count; order++)
        {
            var image = Testing.Infrastructure.PublicMediaImageTestFactory.CreateReadyImage(
                TourId, $"bulk-source-{order}.jpg", $"bulk-640-{order}.jpg", $"sha256:bulk-{order}", "Riders on a mountain pass", order, isCover: false);
            await Images.Upsert(image, ct);
        }
    }

    /// <summary>Creates a client authenticated with the given role.</summary>
    public HttpClient CreateClient(string role = "Admin")
    {
        var client = Host().CreateClient();
        CatalogApiTestHost.ConfigureAuthenticatedClient(client, role);
        return client;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_host is not null)
        {
            await _host.DisposeAsync();
        }

        if (_baseline is not null)
        {
            await _baseline.DisposeAsync();
        }
    }

    private WebApplicationFactory<CatalogApiHostEntryPoint> Host()
    {
        if (_host is not null)
        {
            return _host;
        }

        _baseline = CatalogApiTestHost.Create(_tours, Images, _events);
        _host = _baseline.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<IObjectStore>(Objects));
            services.Replace(ServiceDescriptor.Singleton<IPublicContentStore>(PublicContent));
            foreach (var replace in _overrides)
            {
                replace(services);
            }
        }));
        return _host;
    }
}
