using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Application.Media;

/// <summary>
/// Stores public media image metadata for Catalog tour galleries.
/// </summary>
public interface IPublicMediaImageStore
{
    /// <summary>
    /// Inserts a new image, or replaces the stored image that the given one was read from.
    /// </summary>
    /// <param name="image">The public media image metadata.</param>
    /// <param name="permit">The permit to change the galleries of the image.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The stored image with its new version.</returns>
    /// <exception cref="MediaImageChangedException">The stored image is no longer the version that the given one was read from.</exception>
    /// <exception cref="MediaGalleryPlacementConflictException">
    /// The gallery or the publication of a tour in the permit changed at the same time.
    /// </exception>
    ValueTask<PublicMediaImage> Upsert(PublicMediaImage image, GalleryEditPermit permit, CancellationToken ct);

    /// <summary>
    /// Gets public media image metadata by stable identifier.
    /// </summary>
    /// <param name="imageId">The stable media image identifier.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The media image when one exists; otherwise, <see langword="null" />.</returns>
    ValueTask<PublicMediaImage?> GetImage(Guid imageId, CancellationToken ct);

    /// <summary>
    /// Lists public media images linked to a Catalog tour.
    /// </summary>
    /// <param name="catalogTourId">The Catalog tour identifier.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The linked media images ordered by the store implementation.</returns>
    ValueTask<IReadOnlyList<PublicMediaImage>> ListByTour(Guid catalogTourId, CancellationToken ct);

    /// <summary>Gets the first linked image with a pending accessibility review in gallery order.</summary>
    /// <param name="catalogTourId">The Catalog tour identifier.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The pending image, or <see langword="null"/> when no linked image requires a review.</returns>
    ValueTask<PublicMediaImage?> GetNextPendingReviewByTour(Guid catalogTourId, CancellationToken ct);

    /// <summary>
    /// Lists public media images linked to multiple Catalog tours.
    /// </summary>
    /// <param name="catalogTourIds">The Catalog tour identifiers.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The linked media images keyed by Catalog tour identifier.</returns>
    ValueTask<IReadOnlyDictionary<Guid, IReadOnlyList<PublicMediaImage>>> ListByTours(
        IReadOnlyCollection<Guid> catalogTourIds,
        CancellationToken ct);

    /// <summary>
    /// Lists object keys referenced by public media metadata.
    /// </summary>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The referenced original and responsive variant object keys.</returns>
    ValueTask<IReadOnlyList<string>> ListReferencedObjectKeys(CancellationToken ct);
}
