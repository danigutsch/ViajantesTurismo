using Microsoft.AspNetCore.Mvc;
using SharedKernel.DispositionHold;
using SharedKernel.Mediator;
using SharedKernel.Results;
using SharedKernel.Results.AspNet;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Api.Documents;

/// <summary>Defines the document.hold endpoints that place, release and list disposition holds on a document lineage.</summary>
internal static class DocumentHoldEndpoints
{
    /// <summary>Maps the hold endpoints under the documents group; every route requires the document.hold permission.</summary>
    public static void MapDocumentHoldEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var documentsGroup = app.MapDocumentsGroup();

        documentsGroup.MapPost("/{id:guid}/holds", PlaceHold)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(AdminAuthorization.DocumentHold)
            .Produces<GetDocumentHoldDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict)
            .WithAdminMetadata("PlaceDocumentHold", "Places a disposition hold on the lineage of a document so purges skip it. The caller chooses the identifier of the hold; using it again is a conflict with the code already_created. The 201 Location is the created hold.", "Places a document hold.");

        documentsGroup.MapGet("/{id:guid}/holds", ListHolds)
            .RequireAuthorization(AdminAuthorization.DocumentHold)
            .Produces<IReadOnlyList<GetDocumentHoldDto>>()
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .WithAdminMetadata("ListDocumentHolds", "Lists every hold, released or not, on the lineage of a document.", "Lists document holds.");

        documentsGroup.MapGet("/{id:guid}/holds/{holdId:guid}", GetHold)
            .RequireAuthorization(AdminAuthorization.DocumentHold)
            .Produces<GetDocumentHoldDto>()
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .WithAdminMetadata("GetDocumentHold", "Reads one hold, released or not, on the lineage of a document. An unknown hold and a hold of another document are both not found.", "Gets a document hold.");

        documentsGroup.MapGet("/holds", ListHoldOverview)
            .RequireAuthorization(AdminAuthorization.DocumentHold)
            .Produces<GetDocumentHoldOverviewPageDto>()
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .WithAdminMetadata("ListDocumentHoldOverview", "Lists holds oldest placement first, one bounded page at a time. Filters: state (the states are disjoint: Active is unreleased with a review date at or after now, OverdueReview is unreleased with a review date before now, Released is released), basis, and releasedSince (an ISO 8601 round-trip instant, inclusive). Supply documentId to limit the page to that document's lineage and report whether any hold restrains the lineage. Page defaults to 1 and pageSize to 25, at most 100.", "Lists holds across documents or for one lineage.");

        MapReleaseEndpoints(documentsGroup);
    }

    private static void MapReleaseEndpoints(RouteGroupBuilder documentsGroup)
    {
        documentsGroup.MapPost("/{id:guid}/holds/{holdId:guid}/release", ReleaseHold)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(AdminAuthorization.DocumentHold)
            .Produces<GetDocumentHoldDto>()
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict)
            .WithAdminMetadata("ReleaseDocumentHold", "Requests the release of a disposition hold with an opaque reason code. With one active staff member the hold is released at once; with two or more it stays in effect and the response carries the pending release until a different active member approves it.", "Requests a document hold release.");

        documentsGroup.MapPost("/{id:guid}/holds/{holdId:guid}/release/approve", ApproveRelease)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(AdminAuthorization.DocumentHold)
            .Produces<GetDocumentHoldDto>()
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict)
            .WithAdminMetadata("ApproveDocumentHoldRelease", "Approves the pending release of a disposition hold and releases it. The approver must be a different active staff member than the requester; a self-approval is a conflict and the hold stays in effect.", "Approves a document hold release.");

        documentsGroup.MapPost("/{id:guid}/holds/{holdId:guid}/release/withdraw", WithdrawRelease)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(AdminAuthorization.DocumentHold)
            .Produces<GetDocumentHoldDto>()
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict)
            .WithAdminMetadata("WithdrawDocumentHoldRelease", "Withdraws the pending release of a disposition hold. The hold stays in effect and a new release can be requested under the current staffing. The requester and every other holder of the hold permission may withdraw; a hold without a pending release is a conflict.", "Withdraws a document hold release request.");
    }

    private static async Task<IResult> PlaceHold(
        [FromRoute] Guid id,
        [FromBody] CreateDocumentHoldDto dto,
        [FromServices] ISender sender,
        [FromServices] TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dto);
        if (!Enum.GetNames<HoldBasis>().Contains(dto.Basis, StringComparer.Ordinal)
            || !Enum.TryParse<HoldBasis>(dto.Basis, ignoreCase: false, out var basis))
        {
            return ToError(DocumentHoldErrors.InvalidField("basis"));
        }

        var result = await sender.Send(
            new PlaceDocumentHoldCommand(id, dto.Id, basis, dto.PurposeCode, dto.AuthorityReference, dto.ReviewDueAt, dto.ExpiresAt, DocumentEndpoints.CreateAuditContext(httpContext)),
            ct);
        return result.IsFailure
            ? ToError(result.ConvertError())
            : TypedResults.Created(
                $"/api/v1/documents/{id}/holds/{result.Value.Id}",
                DocumentHoldMapper.MapToGetDocumentHoldDto(result.Value, timeProvider.GetUtcNow()));
    }

    private static async Task<IResult> ListHolds(
        [FromRoute] Guid id,
        [FromServices] ListDocumentHoldsQueryHandler handler,
        CancellationToken ct)
    {
        var result = await handler.Handle(new ListDocumentHoldsQuery(id), ct);
        return result.IsFailure ? ToError(result.ConvertError()) : TypedResults.Ok(result.Value);
    }

    private static async Task<IResult> GetHold(
        [FromRoute] Guid id,
        [FromRoute] Guid holdId,
        [FromServices] GetDocumentHoldQueryHandler handler,
        CancellationToken ct)
    {
        var result = await handler.Handle(new GetDocumentHoldQuery(id, holdId), ct);
        return result.IsFailure ? ToError(result.ConvertError()) : TypedResults.Ok(result.Value);
    }

    private static async Task<IResult> ListHoldOverview(
        [FromQuery] string? state,
        [FromQuery] string? basis,
        [FromQuery] string? releasedSince,
        [FromQuery] string? page,
        [FromQuery] string? pageSize,
        [FromQuery] string? documentId,
        [FromServices] ListDocumentHoldOverviewQueryHandler handler,
        CancellationToken ct)
    {
        var query = DocumentHoldOverviewQueryParser.Parse(state, basis, releasedSince, page, pageSize, documentId);
        if (query.IsFailure)
        {
            return ToError(query.ConvertError());
        }

        var result = await handler.Handle(query.Value, ct);
        return result.IsFailure ? ToError(result.ConvertError()) : TypedResults.Ok(result.Value);
    }

    private static async Task<IResult> ReleaseHold(
        [FromRoute] Guid id,
        [FromRoute] Guid holdId,
        [FromBody] ReleaseDocumentHoldDto dto,
        [FromServices] ISender sender,
        [FromServices] IDocumentHoldQuery holdQuery,
        [FromServices] TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dto);

        var command = new ReleaseDocumentHoldCommand(id, holdId, dto.Id, dto.ReasonCode, DocumentEndpoints.CreateAuditContext(httpContext));
        var result = await AuditLostRace(await sender.Send(command, ct), command, id, holdId, httpContext.RequestServices, ct);
        if (result.IsFailure)
        {
            return ToError(result.ConvertError());
        }

        var pending = await holdQuery.FindPendingReleases([result.Value.Id], ct);
        return TypedResults.Ok(DocumentHoldMapper.MapToGetDocumentHoldDto(result.Value, timeProvider.GetUtcNow(), pending.GetValueOrDefault(result.Value.Id)));
    }

    private static async Task<IResult> ApproveRelease(
        [FromRoute] Guid id,
        [FromRoute] Guid holdId,
        [FromServices] ISender sender,
        [FromServices] TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var command = new ApproveDocumentHoldReleaseCommand(id, holdId, DocumentEndpoints.CreateAuditContext(httpContext));
        var result = await AuditLostRace(await sender.Send(command, ct), command, id, holdId, httpContext.RequestServices, ct);
        return result.IsFailure
            ? ToError(result.ConvertError())
            : TypedResults.Ok(DocumentHoldMapper.MapToGetDocumentHoldDto(result.Value, timeProvider.GetUtcNow()));
    }

    private static async Task<IResult> WithdrawRelease(
        [FromRoute] Guid id,
        [FromRoute] Guid holdId,
        [FromServices] ISender sender,
        [FromServices] TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken ct)
    {
        var command = new WithdrawDocumentHoldReleaseCommand(id, holdId, DocumentEndpoints.CreateAuditContext(httpContext));
        var result = await AuditLostRace(await sender.Send(command, ct), command, id, holdId, httpContext.RequestServices, ct);
        return result.IsFailure
            ? ToError(result.ConvertError())
            : TypedResults.Ok(DocumentHoldMapper.MapToGetDocumentHoldDto(result.Value, timeProvider.GetUtcNow()));
    }

    /// <summary>Records the rejection of a release decision that lost a race. Its own transaction rolled back, so a new scope stores the audit.</summary>
    private static async Task<Result<Hold>> AuditLostRace(
        Result<Hold> result,
        DocumentRejectionAuditedCommand<Result<Hold>> command,
        Guid documentId,
        Guid holdId,
        IServiceProvider services,
        CancellationToken ct)
    {
        if (result.ErrorDetails?.Code != ResultErrorCodes.ConcurrencyConflict)
        {
            return result;
        }

        await using var scope = services.CreateAsyncScope();
        var audit = await scope.ServiceProvider.GetRequiredService<DocumentAuditWriter>().AddHold(
            command.AuditContext, command.AuditOperation, documentId, holdId, null, DocumentAuditOutcome.Rejected, DocumentAuditReasonCode.StateConflict, ct);
        var recorded = DocumentEndpoints.Audited(scope.ServiceProvider, command.AuditOperation, audit, audit);
        return recorded.IsFailure ? recorded.ConvertError<Hold>() : result;
    }

    private static IResult ToError(Result result) => result.Status switch
    {
        ResultStatus.NotFound => result.ToNotFound(),
        ResultStatus.Conflict => result.ToConflict(),
        ResultStatus.Invalid => result.ToValidationProblem(),
        ResultStatus.Unavailable => TypedResults.Problem(result.ErrorDetails?.Detail, statusCode: StatusCodes.Status503ServiceUnavailable),
        _ => TypedResults.Problem("The hold operation could not be completed.", statusCode: StatusCodes.Status500InternalServerError)
    };
}
