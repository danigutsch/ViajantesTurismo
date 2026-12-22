using SharedKernel.EventSourcing;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Domain.Tours;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>
/// A Catalog host over one tour whose event stream and public projection can disagree, with the tour's gallery images.
/// The host starts when a client is requested, after the tour, its events and its images are in place.
/// </summary>
internal sealed class GalleryBoundaryScenario : IAsyncDisposable
{
    private readonly CatalogTourDraftReadModel tour;
    private WebApplicationFactory<CatalogApiMarker>? factory;
    private readonly List<HttpClient> clients = [];

    private GalleryBoundaryScenario(CatalogTourDraftReadModel tour) => this.tour = tour;

    /// <summary>The identifier of the tour.</summary>
    public Guid TourId => tour.CatalogTourId;

    /// <summary>The tour store the host reads.</summary>
    public TestCatalogTourReadModelStore Tours
    {
        get;
    } = new();

    /// <summary>The event store the host appends to.</summary>
    public TestEventStore Events
    {
        get;
    } = new();

    /// <summary>The image store the host reads.</summary>
    public TestPublicMediaImageStore Images
    {
        get;
    } = new();

    /// <summary>
    /// Starts with a tour that is published or not, and whose publication the projection has not yet seen when
    /// <paramref name="publicationPending"/> is true.
    /// </summary>
    public static async Task<GalleryBoundaryScenario> BoundaryTour(bool published, bool publicationPending)
    {
        var scenario = new GalleryBoundaryScenario(CreateTour("TOUR-BOUNDARY", "Boundary Tour", "boundary-tour", published));
        await scenario.Tours.UpsertDraft(scenario.tour, TestContext.Current.CancellationToken);
        scenario.Events.SeedTour(scenario.tour);
        if (publicationPending)
        {
            _ = await scenario.Events.Append(
                scenario.Stream,
                ExpectedStreamRevision.From(StreamRevision.From(1)),
                [new CatalogTourPublished(scenario.TourId)],
                TestContext.Current.CancellationToken);
        }

        return scenario;
    }

    /// <summary>
    /// Starts with a tour whose unpublication was committed to the event stream. The projection still shows the tour
    /// <paramref name="visible"/>, unless <paramref name="caughtUp"/> is true.
    /// </summary>
    public static async Task<GalleryBoundaryScenario> UnpublishPendingTour(bool visible, bool caughtUp)
    {
        var scenario = new GalleryBoundaryScenario(CreateTour("UNPUBLISH-PENDING", "Unpublish Pending", "unpublish-pending", visible));
        await scenario.Tours.UpsertDraft(scenario.tour, TestContext.Current.CancellationToken);
        scenario.Events.SeedTour(scenario.tour);
        _ = await scenario.Events.Append(
            scenario.Stream,
            ExpectedStreamRevision.From(StreamRevision.From(visible ? 3 : 1)),
            visible
                ? [new CatalogTourUnpublished(scenario.TourId)]
                : [new CatalogTourPublished(scenario.TourId), new CatalogTourUnpublished(scenario.TourId)],
            TestContext.Current.CancellationToken);
        if (caughtUp)
        {
            _ = await scenario.Tours.SetPublicationStatus(
                scenario.TourId, false, 4, 4, TimeProvider.System.GetUtcNow(), TestContext.Current.CancellationToken);
        }

        return scenario;
    }

    /// <summary>Stores a ready image linked to the tour.</summary>
    public async Task<PublicMediaImage> AddReadyImage(string source, string variant, string checksum, string altText)
    {
        var image = PublicMediaImageTestFactory.CreateReadyImage(TourId, source, variant, checksum, altText);
        await Images.Upsert(image, GalleryEditPermit.Unrestricted, TestContext.Current.CancellationToken);
        return image;
    }

    /// <summary>Creates a client signed in with the role, starting the host on first use.</summary>
    public HttpClient CreateClientAs(string role)
    {
        factory ??= CatalogApiTestHost.Create(Tours, Images, Events);
        var client = factory.CreateClientAs(role);
        clients.Add(client);
        return client;
    }

    /// <summary>Disposes the clients it created and the host when it was started.</summary>
    public async ValueTask DisposeAsync()
    {
        foreach (var client in clients)
        {
            client.Dispose();
        }

        if (factory is not null)
        {
            await factory.DisposeAsync();
        }
    }

    private StreamId Stream => CatalogTourStreamIds.FromAdminTourId(tour.AdminTourId);

    private static CatalogTourDraftReadModel CreateTour(string identifier, string title, string slug, bool published) =>
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), identifier, title, slug, published, 1, TimeProvider.System.GetUtcNow());
}
