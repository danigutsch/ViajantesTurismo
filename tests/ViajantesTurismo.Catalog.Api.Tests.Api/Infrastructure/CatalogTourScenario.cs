
namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>A Catalog host over a tour store and an empty public content store; the host starts when a client is requested.</summary>
internal sealed class CatalogTourScenario : IAsyncDisposable
{
    private WebApplicationFactory<CatalogApiMarker>? factory;
    private readonly List<HttpClient> clients = [];

    private CatalogTourScenario(Guid tourId) => TourId = tourId;

    /// <summary>The first tour seeded by the scenario.</summary>
    public Guid TourId
    {
        get;
    }

    /// <summary>The tour store the host reads.</summary>
    public TestCatalogTourReadModelStore Tours
    {
        get;
    } = new();

    /// <summary>Seeds one unpublished tour at version 1.</summary>
    public static async Task<CatalogTourScenario> DraftTour(string identifier, string title, string slug)
    {
        var scenario = new CatalogTourScenario(Guid.CreateVersion7());
        await scenario.Tours.SeedUnpublished(scenario.TourId, identifier, title, slug);
        return scenario;
    }

    /// <summary>Seeds another unpublished tour at version 1 and returns its identifier.</summary>
    public async Task<Guid> AddDraftTour(string identifier, string title, string slug, long position)
    {
        var tourId = Guid.CreateVersion7();
        await Tours.SeedUnpublished(tourId, identifier, title, slug, position);
        return tourId;
    }

    /// <summary>Creates a client for the host, starting the host on first use.</summary>
    public HttpClient CreateClient()
    {
        factory ??= CatalogApiTestHost.Create(Tours, new TestPublicContentStore());
        var client = factory.CreateClient();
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
}
