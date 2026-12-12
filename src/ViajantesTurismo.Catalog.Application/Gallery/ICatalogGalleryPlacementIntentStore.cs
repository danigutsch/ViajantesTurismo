namespace ViajantesTurismo.Catalog.Application.Gallery;

/// <summary>Stores accepted gallery placement intents and their local wake-up messages.</summary>
public interface ICatalogGalleryPlacementIntentStore
{
    /// <summary>Commits a snapshot and its outbox message together at the sequence that follows the one the editor saw.</summary>
    /// <returns><see langword="false" /> when another placement already has the sequence.</returns>
    ValueTask<bool> TryEnqueue(
        Guid catalogTourId, long sequence, IReadOnlyList<Guid> photoIds, Guid? coverId, bool canPublish, CancellationToken ct);

    /// <summary>Loads the committed intent at a per-tour sequence.</summary>
    ValueTask<CatalogGalleryPlacementIntent?> GetIntent(Guid catalogTourId, long sequence, CancellationToken ct);

    /// <summary>Gets the latest accepted sequence, or zero for an empty tour journal.</summary>
    ValueTask<long> GetHighWatermark(Guid catalogTourId, CancellationToken ct);
}
