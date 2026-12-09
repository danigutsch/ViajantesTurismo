using Microsoft.AspNetCore.Http.HttpResults;
using SharedKernel.AspNetCore.Authentication;
using ViajantesTurismo.Catalog.Application.Gallery;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Api.Gallery;

/// <summary>Maps the Admin-only, read-only and audited Gallery operations reads on the management Catalog group.</summary>
internal static class GalleryOperationsEndpoints
{
    /// <summary>Registers bounded placement lookups, pending workflow wakes, the diagnostics export and the retry summary.</summary>
    /// <param name="managementCatalog">The Catalog management group.</param>
    internal static void MapGalleryOperationsEndpoints(this IEndpointRouteBuilder managementCatalog)
    {
        managementCatalog.MapGet("/operations/gallery/{catalogTourId:guid}/placements/{sequence:long}", GetGalleryPlacementStatus)
            .WithName(nameof(GetGalleryPlacementStatus))
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .RequireAuthorization(CatalogAuthorization.OperationsRead);
        managementCatalog.MapGet("/operations/gallery/{catalogTourId:guid}/placements/{sequence:long}/diagnostics", GetGalleryPlacementDiagnostics)
            .WithName(nameof(GetGalleryPlacementDiagnostics))
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .RequireAuthorization(CatalogAuthorization.OperationsRead);
        managementCatalog.MapGet("/operations/gallery/original-wakes/{eventId:guid}/placement", GetGalleryPlacementByOriginalWake)
            .WithName(nameof(GetGalleryPlacementByOriginalWake))
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .RequireAuthorization(CatalogAuthorization.OperationsRead);
        managementCatalog.MapGet("/operations/gallery/workflows/{workflowCorrelationId:guid}/pending-wakes", GetGalleryPendingWakesByWorkflow)
            .WithName(nameof(GetGalleryPendingWakesByWorkflow))
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .RequireAuthorization(CatalogAuthorization.OperationsRead);
        managementCatalog.MapGet("/operations/gallery/retry-health", GetCatalogGalleryRetryHealth)
            .WithName(nameof(GetCatalogGalleryRetryHealth))
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .RequireAuthorization(CatalogAuthorization.OperationsRead);
    }

    private static async Task<Results<Ok<GetCatalogGalleryPlacementStatusDto>, BadRequest, NotFound, UnauthorizedHttpResult>> GetGalleryPlacementStatus(
        Guid catalogTourId, long sequence, ICatalogGalleryOperationsQuery query, IGalleryOperationsAccessAudit audit, HttpContext context,
        CancellationToken ct) =>
        await ReadPlacement(GalleryOperationsAccess.PlacementViewed, catalogTourId, sequence, query, audit, context, ct);

    private static async Task<Results<Ok<GetCatalogGalleryPlacementStatusDto>, BadRequest, NotFound, UnauthorizedHttpResult>> GetGalleryPlacementDiagnostics(
        Guid catalogTourId, long sequence, ICatalogGalleryOperationsQuery query, IGalleryOperationsAccessAudit audit, HttpContext context,
        CancellationToken ct) =>
        await ReadPlacement(GalleryOperationsAccess.DiagnosticsExported, catalogTourId, sequence, query, audit, context, ct);

    private static async Task<Results<Ok<GetCatalogGalleryPlacementStatusDto>, BadRequest, NotFound, UnauthorizedHttpResult>> ReadPlacement(
        GalleryOperationsAccess access, Guid catalogTourId, long sequence, ICatalogGalleryOperationsQuery query,
        IGalleryOperationsAccessAudit audit, HttpContext context, CancellationToken ct)
    {
        if (catalogTourId == Guid.Empty || sequence <= 0)
        {
            return TypedResults.BadRequest();
        }

        if (ReadActor(context) is not { } actorId)
        {
            return TypedResults.Unauthorized();
        }

        var placement = await query.Read(catalogTourId, sequence, ct);
        await audit.Record(new GalleryOperationsAccessRecord(access, actorId, catalogTourId, sequence, placement?.IntentId, placement is not null), ct);
        return placement is null ? TypedResults.NotFound() : TypedResults.Ok(placement);
    }

    private static async Task<Results<Ok<GetCatalogGalleryPlacementStatusDto>, BadRequest, NotFound, UnauthorizedHttpResult>> GetGalleryPlacementByOriginalWake(
        Guid eventId, ICatalogGalleryOperationsQuery query, IGalleryOperationsAccessAudit audit, HttpContext context, CancellationToken ct)
    {
        if (eventId == Guid.Empty)
        {
            return TypedResults.BadRequest();
        }

        if (ReadActor(context) is not { } actorId)
        {
            return TypedResults.Unauthorized();
        }

        var placement = await query.ReadByOriginalWake(eventId, ct);
        await audit.Record(new GalleryOperationsAccessRecord(GalleryOperationsAccess.PlacementViewed, actorId,
            placement?.CatalogTourId, placement?.Sequence, eventId, placement is not null), ct);
        return placement is null ? TypedResults.NotFound() : TypedResults.Ok(placement);
    }

    private static async Task<Results<Ok<IReadOnlyList<CatalogGalleryPendingWakeDeliveryDto>>, BadRequest, UnauthorizedHttpResult>> GetGalleryPendingWakesByWorkflow(
        Guid workflowCorrelationId, ICatalogGalleryOperationsQuery query, IGalleryOperationsAccessAudit audit, HttpContext context,
        CancellationToken ct)
    {
        if (workflowCorrelationId == Guid.Empty)
        {
            return TypedResults.BadRequest();
        }

        if (ReadActor(context) is not { } actorId)
        {
            return TypedResults.Unauthorized();
        }

        var pendingWakes = await query.ReadPendingWakesByWorkflow(workflowCorrelationId, ct);
        await audit.Record(new GalleryOperationsAccessRecord(GalleryOperationsAccess.WorkflowTraced, actorId, null, null,
            workflowCorrelationId, pendingWakes.Count > 0), ct);
        return TypedResults.Ok(pendingWakes);
    }

    private static async Task<Ok<GetCatalogGalleryRetryHealthDto>> GetCatalogGalleryRetryHealth(
        ICatalogGalleryOperationsQuery query, TimeProvider clock, CancellationToken ct) =>
        TypedResults.Ok(await query.ReadRetryHealth(clock.GetUtcNow(), ct));

    private static string? ReadActor(HttpContext context) =>
        context.User.GetSubjectId() is { Length: > 0 } actorId && !string.IsNullOrWhiteSpace(actorId) ? actorId : null;
}
