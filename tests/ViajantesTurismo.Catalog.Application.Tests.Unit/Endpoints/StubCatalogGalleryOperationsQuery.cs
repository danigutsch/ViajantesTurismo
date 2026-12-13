using ViajantesTurismo.Catalog.Application.Gallery;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Endpoints;

/// <summary>Answers Gallery operations reads with one known placement and its pending wakes.</summary>
internal sealed class StubCatalogGalleryOperationsQuery(
    GetCatalogGalleryPlacementStatusDto placement, Guid originalWakeEventId, IReadOnlyList<CatalogGalleryPendingWakeDeliveryDto> pendingWakes)
    : ICatalogGalleryOperationsQuery
{
    /// <summary>Gets the number of reads that reached the query.</summary>
    public int Reads
    {
        get;
        private set;
    }

    /// <inheritdoc />
    public ValueTask<GetCatalogGalleryPlacementStatusDto?> Read(Guid catalogTourId, long sequence, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Reads++;
        return ValueTask.FromResult(
            catalogTourId == placement.CatalogTourId && sequence == placement.Sequence ? placement : null);
    }

    /// <inheritdoc />
    public ValueTask<GetCatalogGalleryPlacementStatusDto?> ReadByOriginalWake(Guid eventId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Reads++;
        return ValueTask.FromResult(eventId == originalWakeEventId ? placement : null);
    }

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<CatalogGalleryPendingWakeDeliveryDto>> ReadPendingWakesByWorkflow(Guid workflowCorrelationId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Reads++;
        return ValueTask.FromResult(pendingWakes);
    }

    /// <inheritdoc />
    public ValueTask<GetCatalogGalleryRetryHealthDto> ReadRetryHealth(DateTimeOffset observedAt, CancellationToken ct) =>
        throw new NotSupportedException("The Gallery operations tests do not read retry health.");
}
