using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

/// <summary>Image store stub that accepts writes and returns no images.</summary>
internal sealed class StubPublicMediaImageStore : IPublicMediaImageStore
{
    /// <summary>Accepts the image without storing it.</summary>
    public ValueTask<PublicMediaImage> Upsert(PublicMediaImage image, GalleryEditPermit permit, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        return ValueTask.FromResult(image);
    }

    /// <summary>Always returns <see langword="null" />.</summary>
    public ValueTask<PublicMediaImage?> GetImage(Guid imageId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        return ValueTask.FromResult<PublicMediaImage?>(null);
    }

    /// <summary>Always returns an empty list.</summary>
    public ValueTask<IReadOnlyList<PublicMediaImage>> ListByTour(Guid catalogTourId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        return ValueTask.FromResult<IReadOnlyList<PublicMediaImage>>([]);
    }

    /// <summary>Returns an empty image list for each distinct tour identifier.</summary>
    public ValueTask<PublicMediaImage?> GetNextPendingReviewByTour(Guid catalogTourId, CancellationToken ct) =>
        throw new NotSupportedException();

    /// <inheritdoc />
    public ValueTask<IReadOnlyDictionary<Guid, IReadOnlyList<PublicMediaImage>>> ListByTours(
        IReadOnlyCollection<Guid> catalogTourIds,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        return ValueTask.FromResult<IReadOnlyDictionary<Guid, IReadOnlyList<PublicMediaImage>>>(
            catalogTourIds.Distinct().ToDictionary(tourId => tourId, _ => (IReadOnlyList<PublicMediaImage>)[]));
    }

    /// <summary>Always returns an empty list.</summary>
    public ValueTask<IReadOnlyList<string>> ListReferencedObjectKeys(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        return ValueTask.FromResult<IReadOnlyList<string>>([]);
    }
}
