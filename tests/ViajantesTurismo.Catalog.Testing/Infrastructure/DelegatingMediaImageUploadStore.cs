using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Testing.Infrastructure;

/// <summary>Adapts a test image store for intake tests that exercise validation and storage in isolation.</summary>
public sealed class DelegatingMediaImageUploadStore(IPublicMediaImageStore store) : IMediaImageUploadStore
{
    /// <inheritdoc />
    public async ValueTask<int> CountByTour(Guid catalogTourId, CancellationToken ct) =>
        store is TestPublicMediaImageStore observed
            ? observed.CountByTour(catalogTourId, ct)
            : (await store.ListByTour(catalogTourId, ct).ConfigureAwait(false)).Count;

    /// <inheritdoc />
    public async ValueTask<IMediaImageUploadLease> Reserve(Guid imageId, string fingerprint, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return new UploadLease(store, await store.GetImage(imageId, ct).ConfigureAwait(false));
    }

    private sealed class UploadLease(IPublicMediaImageStore store, PublicMediaImage? existingImage) : IMediaImageUploadLease
    {
        public PublicMediaImage? ExistingImage => existingImage;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        public async ValueTask Save(PublicMediaImage image, bool? canPublishGalleryPlacement, CancellationToken ct) => await store.Upsert(image, ct);
    }
}
