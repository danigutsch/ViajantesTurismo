using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.UnitTests.Endpoints;

/// <summary>Serves each image once and reports it missing on every later read, as when it is deleted between two reads.</summary>
internal sealed class VanishingPublicMediaImageStore(IPublicMediaImageStore inner) : IPublicMediaImageStore
{
    private readonly HashSet<Guid> _served = [];

    /// <summary>Gets the number of images written through this store.</summary>
    public int Upserts
    {
        get;
        private set;
    }

    /// <inheritdoc />
    public async ValueTask Upsert(PublicMediaImage image, CancellationToken ct)
    {
        Upserts++;
        await inner.Upsert(image, ct);
    }

    /// <inheritdoc />
    public async ValueTask<PublicMediaImage?> GetImage(Guid imageId, CancellationToken ct)
    {
        bool firstRead;
        lock (_served)
        {
            firstRead = _served.Add(imageId);
        }

        return firstRead ? await inner.GetImage(imageId, ct) : null;
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<PublicMediaImage>> ListByTour(Guid catalogTourId, CancellationToken ct) =>
        await inner.ListByTour(catalogTourId, ct);

    /// <inheritdoc />
    public async ValueTask<PublicMediaImage?> GetNextPendingReviewByTour(Guid catalogTourId, CancellationToken ct) =>
        await inner.GetNextPendingReviewByTour(catalogTourId, ct);

    /// <inheritdoc />
    public async ValueTask<IReadOnlyDictionary<Guid, IReadOnlyList<PublicMediaImage>>> ListByTours(
        IReadOnlyCollection<Guid> catalogTourIds, CancellationToken ct) =>
        await inner.ListByTours(catalogTourIds, ct);

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<string>> ListReferencedObjectKeys(CancellationToken ct) =>
        await inner.ListReferencedObjectKeys(ct);
}
