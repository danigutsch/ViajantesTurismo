using SharedKernel.Testing.ObjectStorage;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Domain.PublicContent;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>
/// A Catalog host over empty fake tour, image and object stores, with at most one tour. The test adds the images and objects
/// that make its case and creates the host only when it asks for a client, so every store is filled before the host starts.
/// </summary>
internal sealed class CatalogMediaScenario : IAsyncDisposable
{
    private WebApplicationFactory<CatalogApiMarker>? factory;
    private readonly List<HttpClient> clients = [];

    private CatalogMediaScenario(Guid tourId) => TourId = tourId;

    /// <summary>The tour that the images created by this scenario link to.</summary>
    public Guid TourId
    {
        get;
    }

    /// <summary>The tour store the host reads.</summary>
    public TestCatalogTourReadModelStore Tours
    {
        get;
    } = new();

    /// <summary>The image store the host reads.</summary>
    public TestPublicMediaImageStore Media
    {
        get;
    } = new();

    /// <summary>The object store the host reads media objects from.</summary>
    public InMemoryObjectStore Objects
    {
        get;
    } = MediaObjectStoreTestFactory.Create();

    /// <summary>Seeds a published tour named <c>Published Tour</c> with the slug <c>published-tour</c>.</summary>
    public static async Task<CatalogMediaScenario> PublishedTour()
    {
        var scenario = new CatalogMediaScenario(Guid.CreateVersion7());
        await scenario.Tours.SeedPublished(scenario.TourId, "TOUR-2026", "Published Tour", "published-tour");
        return scenario;
    }

    /// <summary>Seeds an unpublished tour named <c>Draft Tour</c> with the slug <c>draft-tour</c>.</summary>
    public static async Task<CatalogMediaScenario> UnpublishedTour()
    {
        var scenario = new CatalogMediaScenario(Guid.CreateVersion7());
        await scenario.Tours.SeedUnpublished(scenario.TourId, "TOUR-2026", "Draft Tour", "draft-tour");
        return scenario;
    }

    /// <summary>Starts with no tour; images link to a tour identifier that no store knows.</summary>
    public static CatalogMediaScenario WithoutTour() => new(Guid.CreateVersion7());

    /// <summary>Creates a ready image with one 640 px JPEG rendition linked to the scenario's tour, without storing it.</summary>
    public PublicMediaImage NewReadyImage(string sourceName, string variantName, string checksum, string altText) =>
        PublicMediaImageTestFactory.CreateReadyImage(TourId, sourceName, variantName, checksum, altText);

    /// <summary>Stores the image.</summary>
    public async Task Add(PublicMediaImage image) =>
        await Media.Upsert(image, GalleryEditPermit.Unrestricted, TestContext.Current.CancellationToken);

    /// <summary>Creates a ready image with one 640 px JPEG rendition linked to the scenario's tour and stores it.</summary>
    public async Task<PublicMediaImage> AddReadyImage(string sourceName, string variantName, string checksum, string altText)
    {
        var image = NewReadyImage(sourceName, variantName, checksum, altText);
        await Add(image);
        return image;
    }

    /// <summary>Creates a ready image whose English accessibility text is an AI draft awaiting review, links it to the scenario's tour and stores it.</summary>
    public async Task<PublicMediaImage> AddImageAwaitingReview(
        string sourceName, string variantName, string checksum, string altText, string draftText)
    {
        var image = NewReadyImage(sourceName, variantName, checksum, altText);
        var draft = image.SetAiDraftAccessibilityText(PublicContentCultures.EnglishUnitedStates, draftText, null);
        if (draft.IsFailure)
        {
            throw new InvalidOperationException(draft.ErrorDetails.Detail);
        }

        await Add(image);
        return image;
    }

    /// <summary>Places the image as the only and cover photo of the scenario's tour gallery.</summary>
    public async Task PlaceInGallery(PublicMediaImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        await Tours.PlaceGallery(TourId, [image.Id], image.Id, TestContext.Current.CancellationToken);
    }

    /// <summary>Creates a client for the host, starting the host on first use.</summary>
    public HttpClient CreateClient()
    {
        factory ??= CatalogApiTestHost.Create(Tours, Media, Objects);
        var client = factory.CreateClient();
        clients.Add(client);
        return client;
    }

    /// <summary>Creates a client signed in with the role, starting the host on first use.</summary>
    public HttpClient CreateClientAs(string role)
    {
        var client = CreateClient();
        CatalogApiTestHost.ConfigureAuthenticatedClient(client, role);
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
