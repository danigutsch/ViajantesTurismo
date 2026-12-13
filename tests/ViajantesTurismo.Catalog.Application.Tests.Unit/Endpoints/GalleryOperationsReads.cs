using ViajantesTurismo.Catalog.Application.Gallery;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Endpoints;

/// <summary>Backs a host's Gallery operations reads with one known placement, its original wake and one pending workflow wake.</summary>
internal sealed class GalleryOperationsReads
{
    private const string OperationsPath = "/api/v1/catalog/operations/gallery";

    private GalleryOperationsReads(Guid tourId)
    {
        Placement = new GetCatalogGalleryPlacementStatusDto(
            tourId, 3, Guid.CreateVersion7(), CatalogGalleryPlacementStatusDto.Pending, null, TimeProvider.System.GetUtcNow(), null);
        Query = new StubCatalogGalleryOperationsQuery(
            Placement,
            OriginalWakeEventId,
            [new CatalogGalleryPendingWakeDeliveryDto(Guid.CreateVersion7(), TimeProvider.System.GetUtcNow(), 0, null, null)]);
    }

    /// <summary>Gets the only placement the host knows.</summary>
    public GetCatalogGalleryPlacementStatusDto Placement
    {
        get;
    }

    /// <summary>Gets the wake event that originally requested <see cref="Placement" />.</summary>
    public Guid OriginalWakeEventId { get; } = Guid.CreateVersion7();

    /// <summary>Gets the workflow whose pending wakes are traced.</summary>
    public Guid WorkflowCorrelationId { get; } = Guid.CreateVersion7();

    /// <summary>Gets the query behind the operations reads.</summary>
    public StubCatalogGalleryOperationsQuery Query
    {
        get;
    }

    /// <summary>Gets the access audit written by the operations reads.</summary>
    public TestGalleryOperationsAccessAudit Audit { get; } = new();

    /// <summary>Replaces the host's operations query and access audit; call before the first client is created.</summary>
    public static GalleryOperationsReads Attach(CatalogTourEndpointScenario host)
    {
        var reads = new GalleryOperationsReads(host.TourId);
        host.Replace<ICatalogGalleryOperationsQuery>(reads.Query);
        host.Replace<IGalleryOperationsAccessAudit>(reads.Audit);
        return reads;
    }

    /// <summary>Builds the address of a placement read, optionally of its diagnostics export.</summary>
    public Uri PlacementPath(long sequence, string suffix = "") =>
        new($"{OperationsPath}/{Placement.CatalogTourId}/placements/{sequence}{suffix}", UriKind.Relative);

    /// <summary>Builds the address of the placement requested by a wake event.</summary>
    public static Uri OriginalWakePath(Guid eventId) => new($"{OperationsPath}/original-wakes/{eventId}/placement", UriKind.Relative);

    /// <summary>Builds the address of the pending wakes of the traced workflow.</summary>
    public Uri PendingWakesPath() => new($"{OperationsPath}/workflows/{WorkflowCorrelationId}/pending-wakes", UriKind.Relative);

    /// <summary>Builds one of the three audited reads by name: placement, original-wake or pending-wakes.</summary>
    public Uri AuditedPath(string read) => read switch
    {
        "placement" => PlacementPath(Placement.Sequence),
        "original-wake" => OriginalWakePath(OriginalWakeEventId),
        "pending-wakes" => PendingWakesPath(),
        _ => throw new ArgumentOutOfRangeException(nameof(read), read, "Unknown Gallery operations read.")
    };
}
