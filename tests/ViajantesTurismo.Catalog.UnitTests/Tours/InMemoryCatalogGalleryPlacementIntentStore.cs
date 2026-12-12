using ViajantesTurismo.Catalog.Application.Gallery;

namespace ViajantesTurismo.Catalog.UnitTests.Tours;

/// <summary>Keeps accepted gallery placement intents in memory, in acceptance order per tour.</summary>
internal sealed class InMemoryCatalogGalleryPlacementIntentStore : ICatalogGalleryPlacementIntentStore
{
    private readonly Dictionary<Guid, List<CatalogGalleryPlacementIntent>> journals = [];

    /// <inheritdoc />
    public ValueTask<long> Enqueue(Guid catalogTourId, IReadOnlyList<Guid> photoIds, Guid? coverId, bool canPublish, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return ValueTask.FromResult(Append(catalogTourId, photoIds, coverId, canPublish, appendsUploadedPhoto: false));
    }

    /// <summary>Journals an upload that appends one photo to the tour gallery and returns its sequence.</summary>
    internal long EnqueueUpload(Guid catalogTourId, Guid photoId, bool canPublish) =>
        Append(catalogTourId, [photoId], coverId: null, canPublish, appendsUploadedPhoto: true);

    /// <inheritdoc />
    public ValueTask<CatalogGalleryPlacementIntent?> GetIntent(Guid catalogTourId, long sequence, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var intent = journals.TryGetValue(catalogTourId, out var journal) && sequence > 0 && sequence <= journal.Count
            ? journal[(int)sequence - 1]
            : null;
        return ValueTask.FromResult(intent);
    }

    /// <inheritdoc />
    public ValueTask<long> GetHighWatermark(Guid catalogTourId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return ValueTask.FromResult(journals.TryGetValue(catalogTourId, out var journal) ? journal.Count : 0L);
    }

    private long Append(Guid catalogTourId, IReadOnlyList<Guid> photoIds, Guid? coverId, bool canPublish, bool appendsUploadedPhoto)
    {
        if (!journals.TryGetValue(catalogTourId, out var journal))
        {
            journal = [];
            journals.Add(catalogTourId, journal);
        }

        var sequence = journal.Count + 1L;
        journal.Add(new CatalogGalleryPlacementIntent(
            Guid.CreateVersion7(), sequence, Array.AsReadOnly(photoIds.ToArray()), coverId, canPublish, appendsUploadedPhoto));
        return sequence;
    }
}
