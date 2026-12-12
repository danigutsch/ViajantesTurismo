using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.UnitTests.Media;

/// <summary>Upload store whose every reservation finds the image already stored for the same upload.</summary>
/// <param name="existing">The image stored by the earlier identical upload.</param>
internal sealed class ExistingImageUploadStore(PublicMediaImage existing) : IMediaImageUploadStore
{
    private readonly List<string> fingerprints = [];

    /// <summary>Gets the upload fingerprints reserved so far.</summary>
    public IReadOnlyList<string> Fingerprints => fingerprints;

    /// <summary>Gets how many images were saved through a reservation.</summary>
    public int SaveCount
    {
        get; private set;
    }

    /// <inheritdoc />
    public ValueTask<int> CountByTour(Guid catalogTourId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return ValueTask.FromResult(existing.BelongsToTour(catalogTourId) ? 1 : 0);
    }

    /// <inheritdoc />
    public ValueTask<IMediaImageUploadLease> Reserve(Guid imageId, string fingerprint, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        fingerprints.Add(fingerprint);
        return ValueTask.FromResult<IMediaImageUploadLease>(new Lease(this, existing));
    }

    private sealed class Lease(ExistingImageUploadStore store, PublicMediaImage existing) : IMediaImageUploadLease
    {
        public PublicMediaImage? ExistingImage => existing;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        public ValueTask Save(PublicMediaImage image, bool? canPublishGalleryPlacement, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            store.SaveCount++;
            return ValueTask.CompletedTask;
        }
    }
}
