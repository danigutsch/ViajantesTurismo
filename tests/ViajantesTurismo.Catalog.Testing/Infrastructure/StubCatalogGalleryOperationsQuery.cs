using ViajantesTurismo.Catalog.Application.Gallery;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Testing.Infrastructure;

/// <summary>Answers Gallery operations reads that match one known placement and records what each read asked for.</summary>
/// <param name="placement">The only known placement, or <see langword="null" /> when no placement exists.</param>
/// <param name="retryHealth">The retry health to report, or <see langword="null" /> when no wake waits for a retry.</param>
public sealed class StubCatalogGalleryOperationsQuery(
    GetCatalogGalleryPlacementStatusDto? placement, GetCatalogGalleryRetryHealthDto? retryHealth = null) : ICatalogGalleryOperationsQuery
{
    /// <summary>Gets the number of reads that reached the query.</summary>
    public int Reads
    {
        get;
        private set;
    }

    /// <summary>Gets the tour and the sequence of the last placement read.</summary>
    public (Guid TourId, long Sequence)? Request
    {
        get;
        private set;
    }

    /// <summary>Gets the wake event of the last original wake read.</summary>
    public Guid? OriginalWakeRequest
    {
        get;
        private set;
    }

    /// <summary>Gets the workflow of the last pending wakes read.</summary>
    public Guid? PendingWakesWorkflowRequest
    {
        get;
        private set;
    }

    /// <summary>Gets the observation time of the last retry health read.</summary>
    public DateTimeOffset? RetryHealthRequest
    {
        get;
        private set;
    }

    /// <inheritdoc />
    public ValueTask<GetCatalogGalleryPlacementStatusDto?> Read(Guid catalogTourId, long sequence, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Reads++;
        Request = (catalogTourId, sequence);
        return ValueTask.FromResult(placement?.CatalogTourId == catalogTourId && placement.Sequence == sequence ? placement : null);
    }

    /// <inheritdoc />
    public ValueTask<GetCatalogGalleryPlacementStatusDto?> ReadByOriginalWake(Guid eventId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Reads++;
        OriginalWakeRequest = eventId;
        return ValueTask.FromResult(placement?.IntentId == eventId ? placement : null);
    }

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<CatalogGalleryPendingWakeDeliveryDto>> ReadPendingWakesByWorkflow(Guid workflowCorrelationId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Reads++;
        PendingWakesWorkflowRequest = workflowCorrelationId;
        return ValueTask.FromResult(placement?.IntentId == workflowCorrelationId ? placement.RelatedPendingWakes ?? [] : []);
    }

    /// <inheritdoc />
    public ValueTask<GetCatalogGalleryRetryHealthDto> ReadRetryHealth(DateTimeOffset observedAt, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Reads++;
        RetryHealthRequest = observedAt;
        return ValueTask.FromResult(retryHealth ?? new GetCatalogGalleryRetryHealthDto(0, null));
    }
}
