using SharedKernel.EventSourcing;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents.Tours;
using ViajantesTurismo.Catalog.Application.Gallery;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.Catalog.UnitTests.Tours;

/// <summary>Wires Catalog tour authoring over in-memory stores and stages tours, photos and retirements for it.</summary>
internal sealed class CatalogTourAuthoringScenario
{
    private readonly TestEventStore eventStore = new();
    private readonly TestPublicMediaImageStore images = new();
    private int photoCount;

    /// <summary>Creates an empty scenario.</summary>
    internal CatalogTourAuthoringScenario()
    {
        var mutationLock = new TestCatalogTourMutationLock();
        var projection = new CatalogTourReadModelProjection(ReadModel, Intents);
        Service = new CatalogTourPresentationService(eventStore, ReadModel, SlugLock, mutationLock, projection, images, Intents);
        PlacementQueued = new CatalogGalleryPlacementQueuedHandler(Service);
        MutationGuard = new CatalogGalleryMutationGuard(mutationLock, ReadModel, eventStore);
    }

    /// <summary>Gets the tour projection store.</summary>
    internal TestCatalogTourReadModelStore ReadModel { get; } = new();

    /// <summary>Gets the placement intent journal.</summary>
    internal InMemoryCatalogGalleryPlacementIntentStore Intents { get; } = new();

    /// <summary>Gets the slug lock, which records the slugs it was asked to guard.</summary>
    internal TestCatalogTourSlugLock SlugLock { get; } = new();

    /// <summary>Gets the authoring service under test.</summary>
    internal CatalogTourPresentationService Service
    {
        get;
    }

    /// <summary>Gets the handler that drains queued placements when their wake arrives.</summary>
    internal CatalogGalleryPlacementQueuedHandler PlacementQueued
    {
        get;
    }

    /// <summary>Gets the guard that serializes gallery mutations made outside the authoring service.</summary>
    internal CatalogGalleryMutationGuard MutationGuard
    {
        get;
    }

    /// <summary>Creates a presentation service over this scenario's stream whose projection reads go through the given store.</summary>
    internal CatalogTourPresentationService CreateServiceReading(ICatalogTourReadModelStore readModel) =>
        new(eventStore, readModel, SlugLock, new TestCatalogTourMutationLock(), new CatalogTourReadModelProjection(ReadModel, Intents), images, Intents);

    /// <summary>Stages an unpublished tour at stream version 1.</summary>
    internal async Task<CatalogTourDraftReadModel> SeedDraft(string slug, CancellationToken ct)
    {
        var tour = new CatalogTourDraftReadModel(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "TOUR-2026", "Andes 2026", slug, IsPublished: false, Position: 0,
            TimeProvider.System.GetUtcNow());
        eventStore.SeedTour(tour);
        await ReadModel.UpsertDraft(tour, ct);
        return tour;
    }

    /// <summary>Stages a published tour at stream version 3.</summary>
    internal async Task<CatalogTourDraftReadModel> SeedPublished(string slug, CancellationToken ct)
    {
        var tour = new CatalogTourDraftReadModel(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "TOUR-2026", "Andes 2026", slug, IsPublished: true, Position: 0,
            TimeProvider.System.GetUtcNow())
        {
            Summary = "Ride the Andes.",
            StreamVersion = 3
        };
        eventStore.SeedTour(tour);
        await ReadModel.UpsertDraft(tour, ct);
        return tour;
    }

    /// <summary>Stages a projection row whose identifier differs from the tour recorded in its stream.</summary>
    internal async Task<CatalogTourDraftReadModel> SeedProjectionOfAnotherTour(CatalogTourDraftReadModel tour, CancellationToken ct)
    {
        var other = tour with
        {
            CatalogTourId = Guid.CreateVersion7()
        };
        await ReadModel.UpsertDraft(other, ct);
        return other;
    }

    /// <summary>Links a ready photo to the tour and returns its identifier.</summary>
    internal async Task<Guid> AddPhoto(Guid catalogTourId, int displayOrder, bool isCover, CancellationToken ct)
    {
        var number = Interlocked.Increment(ref photoCount);
        var image = Testing.Infrastructure.PublicMediaImageTestFactory.CreateReadyImage(
            catalogTourId, $"source-{number}.jpg", $"variant-{number}.jpg", $"sha256:{number}", $"Photo {number}", displayOrder, isCover);
        await images.Upsert(image, ct);
        return image.Id;
    }

    /// <summary>Retires the tour through the Admin retirement handler.</summary>
    internal async Task Retire(CatalogTourDraftReadModel tour, CancellationToken ct)
    {
        var handler = new AdminTourRetiredIntegrationHandler(eventStore, ReadModel);
        await handler.Handle(
            new AdminTourRetiredIntegrationEvent(Guid.CreateVersion7(), TimeProvider.System.GetUtcNow(), tour.AdminTourId, Guid.CreateVersion7()),
            ct);
    }

    /// <summary>Reads the stored events of the tour in revision order.</summary>
    internal async Task<IReadOnlyList<EventEnvelope>> Stream(CatalogTourDraftReadModel tour, CancellationToken ct)
    {
        var stream = await eventStore.Load(CatalogTourStreamIds.FromAdminTourId(tour.AdminTourId), afterRevision: null, ct);
        return [.. stream.OrderBy(envelope => envelope.Revision.Value)];
    }
}
