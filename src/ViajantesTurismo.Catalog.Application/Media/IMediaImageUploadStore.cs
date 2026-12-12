using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Application.Media;

/// <summary>Finds and stores uploaded images, each with the private fingerprint of its content and editorial values.</summary>
public interface IMediaImageUploadStore
{
    /// <summary>Counts the images already linked to the tour for upload placement.</summary>
    /// <param name="catalogTourId">The Catalog tour identifier.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The count of images linked to the tour.</returns>
    ValueTask<int> CountByTour(Guid catalogTourId, CancellationToken ct);

    /// <summary>
    /// Finds the stored image that already has the identifier, or whose content, editorial attributes and gallery scope match.
    /// </summary>
    /// <param name="imageId">The identifier the caller chose for the new image.</param>
    /// <param name="fingerprint">The private, versioned upload fingerprint.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The image with the identifier, else the matching image, else <see langword="null" />.</returns>
    ValueTask<PublicMediaImage?> FindExisting(Guid imageId, string fingerprint, CancellationToken ct);

    /// <summary>Commits a new image, its fingerprint, any authorized placement and staged integration events.</summary>
    /// <param name="image">The new image.</param>
    /// <param name="fingerprint">The private, versioned upload fingerprint.</param>
    /// <param name="permit">The editor's permit to place the image in its galleries, if placement is required.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <exception cref="MediaImageAlreadyStoredException">Another upload stored an image with the same identifier first.</exception>
    /// <exception cref="MediaGalleryPlacementConflictException">The gallery, its tour or the same upload changed at the same time.</exception>
    ValueTask Add(PublicMediaImage image, string fingerprint, GalleryEditPermit? permit, CancellationToken ct);
}
