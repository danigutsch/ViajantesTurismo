using ViajantesTurismo.Catalog.Application.Gallery;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

/// <summary>Keeps accepted gallery placement intents in memory, in acceptance order per tour.</summary>
internal sealed class InMemoryCatalogGalleryPlacementIntentStore : ICatalogGalleryPlacementIntentStore
{
    private readonly Dictionary<Guid, List<CatalogGalleryPlacementIntent>> journals = [];

    /// <inheritdoc />
    public async ValueTask<bool> TryEnqueue(
        Guid catalogTourId, long sequence, IReadOnlyList<Guid> photoIds, Guid? coverId, bool canPublish, CancellationToken ct)
    {
        if (sequence != await GetHighWatermark(catalogTourId, ct) + 1)
        {
            return false;
        }

        _ = Append(catalogTourId, photoIds, coverId, canPublish, appendsUploadedPhoto: false);
        return true;
    }

    /// <summary>Journals a placement at the next sequence, which it returns.</summary>
    internal long Enqueue(Guid catalogTourId, IReadOnlyList<Guid> photoIds, Guid? coverId, bool canPublish) =>
        Append(catalogTourId, photoIds, coverId, canPublish, appendsUploadedPhoto: false);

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
