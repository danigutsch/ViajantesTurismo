using ViajantesTurismo.Catalog.Application.Gallery;

namespace ViajantesTurismo.Catalog.UnitTests.Tours;

/// <summary>Records the bootstrap resumptions a projection requests; the other journal operations are not expected.</summary>
internal sealed class RecordingCatalogGalleryPlacementIntentStore : ICatalogGalleryPlacementIntentStore
{
    private readonly List<(Guid CatalogTourId, long ThroughSequence, Guid BootstrapEventId)> resumptions = [];

    /// <summary>Gets the bootstrap resumptions in the order they were requested.</summary>
    public IReadOnlyList<(Guid CatalogTourId, long ThroughSequence, Guid BootstrapEventId)> Resumptions => resumptions;

    /// <inheritdoc />
    public ValueTask<long> Enqueue(Guid catalogTourId, IReadOnlyList<Guid> photoIds, Guid? coverId, bool canPublish, CancellationToken ct) =>
        throw new NotSupportedException();

    /// <inheritdoc />
    public ValueTask<CatalogGalleryPlacementIntent?> GetIntent(Guid catalogTourId, long sequence, CancellationToken ct) =>
        throw new NotSupportedException();

    /// <inheritdoc />
    public ValueTask<long> GetHighWatermark(Guid catalogTourId, CancellationToken ct) => throw new NotSupportedException();

    /// <inheritdoc />
    public ValueTask ResumeBootstrap(Guid catalogTourId, long throughSequence, Guid bootstrapEventId, CancellationToken ct)
    {
        resumptions.Add((catalogTourId, throughSequence, bootstrapEventId));
        return ValueTask.CompletedTask;
    }
}
