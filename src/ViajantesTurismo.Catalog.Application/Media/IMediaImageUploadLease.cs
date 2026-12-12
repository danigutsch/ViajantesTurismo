using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Application.Media;

/// <summary>Holds exclusive access to the upload fingerprint until completion or disposal.</summary>
public interface IMediaImageUploadLease : IAsyncDisposable
{
    /// <summary>Gets the stored image that already has the identifier, or whose content, editorial attributes, and gallery scope match.</summary>
    PublicMediaImage? ExistingImage
    {
        get;
    }

    /// <summary>Commits a new image, its fingerprint, any authorized placement and staged integration events.</summary>
    /// <param name="image">The new image.</param>
    /// <param name="canPublishGalleryPlacement">The authorized editor's publication capability, if placement is required.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <exception cref="MediaImageAlreadyStoredException">Another upload stored an image with the same identifier first.</exception>
    /// <exception cref="MediaGalleryPlacementConflictException">A concurrent edit changed the gallery placement.</exception>
    ValueTask Save(PublicMediaImage image, bool? canPublishGalleryPlacement, CancellationToken ct);
}
