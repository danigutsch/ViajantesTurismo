using System.Net;
using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Application.Operations;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Contracts.Http;
using ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Messaging;
using ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Tours;

namespace ViajantesTurismo.AppHost.Tests.Management;

/// <summary>
/// Answers the workflow trace's four reads from the registered Catalog Gallery and Admin delivery queries on PostgreSQL,
/// as the authenticated APIs would, without the HTTP hop.
/// </summary>
/// <param name="gallery">The Catalog database scenario that holds the placement and its Gallery wakes.</param>
/// <param name="admin">The Admin database scenario that holds the outbox and the Catalog transport.</param>
internal sealed class WorkflowTracePostgreSqlSources(CatalogGalleryIntentPostgreSqlScenario gallery, MessagingControlPostgreSqlScenario admin)
    : ICatalogGalleryOperationsApiClient, IMessagingHealthApiClient
{
    private const int PageSize = 50;

    /// <inheritdoc />
    public async Task<HttpOutcome<GetCatalogGalleryPlacementStatusDto>> ReadByOriginalWake(Guid eventId, CancellationToken ct)
    {
        var placement = await gallery.GalleryOperations.ReadByOriginalWake(eventId, ct);
        return placement is null
            ? HttpOutcomeMapper.Status<GetCatalogGalleryPlacementStatusDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound)
            : HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, placement);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<IReadOnlyList<CatalogGalleryPendingWakeDeliveryDto>>> ReadPendingWakesByWorkflow(
        Guid workflowCorrelationId, CancellationToken ct) =>
        HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, await gallery.GalleryOperations.ReadPendingWakesByWorkflow(workflowCorrelationId, ct));

    /// <inheritdoc />
    public async Task<HttpOutcome<GetOutboxDeliveryPageDto>> ReadOutboxDelivery(OutboxDeliveryFilters filters, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(filters);
        var request = new OutboxDeliveryRequest(
            filters.EventId, filters.EventType, filters.RecordedSince, filters.AfterRecordedAt, filters.AfterStorageId, PageSize)
        {
            WorkflowCorrelationId = filters.WorkflowCorrelationId,
            IncludePublished = filters.IncludePublished,
        };
        return HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, await admin.ReadOutboxDelivery(request, ct));
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<GetCatalogDeliveryPageDto>> ReadCatalogDelivery(CatalogDeliveryFilters filters, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(filters);
        var request = new CatalogDeliveryRequest(
            filters.EventId, filters.EventType, filters.RecordedSince, filters.AfterRecordedAt, filters.AfterStorageId, PageSize)
        {
            WorkflowCorrelationId = filters.WorkflowCorrelationId,
        };
        return HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, await admin.ReadCatalogDelivery(request, ct));
    }

    /// <inheritdoc />
    public Task<HttpOutcome<GetCatalogGalleryPlacementStatusDto>> Read(Guid catalogTourId, long sequence, CancellationToken ct) =>
        throw new NotSupportedException("The workflow trace reads placements by their original wake.");

    /// <inheritdoc />
    public Task<HttpOutcome<GetCatalogGalleryPlacementStatusDto>> ReadDiagnostics(Guid catalogTourId, long sequence, CancellationToken ct) =>
        throw new NotSupportedException("The workflow trace does not download diagnostics.");

    /// <inheritdoc />
    public Task<HttpOutcome<GetCatalogGalleryRetryHealthDto>> GetRetryHealth(CancellationToken ct) =>
        throw new NotSupportedException("The workflow trace does not read retry health.");

    /// <inheritdoc />
    public Task<HttpOutcome<GetMessagingHealthDto>> ReadMessagingHealth(CancellationToken ct) =>
        throw new NotSupportedException("The workflow trace does not read the messaging summary.");
}
