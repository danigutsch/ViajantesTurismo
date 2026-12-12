using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using SharedKernel.AspNetCore.Authentication;
using SharedKernel.Mediator;
using SharedKernel.Results;
using SharedKernel.Results.AspNet;
using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Privacy;

/// <summary>Maps the Admin-only, audited data-subject request cases.</summary>
internal static class SubjectRequestEndpoints
{
    /// <summary>Registers the case routes; every route requires <see cref="AdminAuthorization.PrivacySubjectRequest" />.</summary>
    /// <param name="app">The Admin API under configuration.</param>
    public static void MapSubjectRequestEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var privacy = app.MapPrivacyGroup();
        privacy.MapGet("/subject-requests", List)
            .WithAdminMetadata("ListSubjectRequests",
                "Lists the most recent data-subject request cases, newest first, with opaque codes, actors, dates and counts only.",
                "Lists data-subject requests.");
        privacy.MapGet("/subject-requests/{id:guid}", Find)
            .WithAdminMetadata("GetSubjectRequest", "Reads one data-subject request case.", "Gets a data-subject request.");
        privacy.MapPost("/subject-requests", Open)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .Produces(StatusCodes.Status429TooManyRequests)
            .WithAdminMetadata("OpenSubjectRequest",
                "Opens an audited data-subject request case for an Admin customer under the identifier that the caller chose. A repeat is a conflict and opens no second case.",
                "Opens a data-subject request.");
        privacy.MapPost("/subject-requests/{id:guid}/identity-verification", VerifyIdentity)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .Produces(StatusCodes.Status429TooManyRequests)
            .WithAdminMetadata("VerifySubjectIdentity",
                "Records how the requester's identity was verified. Only an opaque evidence reference is kept, and the audit records the method without it.",
                "Verifies a requester's identity.");
        privacy.MapPost("/subject-requests/{id:guid}/rejection", Reject)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .Produces(StatusCodes.Status429TooManyRequests)
            .WithAdminMetadata("RejectSubjectRequest",
                "Closes an unfulfilled case with an opaque reason code.",
                "Rejects a data-subject request.");
        privacy.MapPost("/subject-requests/{id:guid}/access-export", Export)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .Produces(StatusCodes.Status429TooManyRequests)
            .WithAdminMetadata("DeliverSubjectAccessExport",
                "Builds the access export of a verified access case and audits the delivery. Each repeated delivery is audited again.",
                "Delivers a data-subject access export.");
        privacy.MapPost("/subject-requests/{id:guid}/erasure", RequestErasure)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .Produces(StatusCodes.Status429TooManyRequests)
            .WithAdminMetadata("RequestSubjectErasure",
                "Requests the erasure of a verified erasure case. With one active staff member it is carried out at once; with two or more a different active member must approve it.",
                "Requests a data-subject erasure.");
        privacy.MapPost("/subject-requests/{id:guid}/erasure/approval", ApproveErasure)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .Produces(StatusCodes.Status429TooManyRequests)
            .WithAdminMetadata("ApproveSubjectErasure",
                "Approves and carries out a pending erasure. While two or more staff members are active the approver must be a different active member. A disposition hold refuses the erasure.",
                "Approves a data-subject erasure.");
    }

    private static async Task<Ok<GetSubjectRequestsDto>> List([FromServices] ISubjectRequestQuery query, CancellationToken ct) =>
        TypedResults.Ok(await query.List(ct));

    private static async Task<Results<Ok<GetSubjectRequestDto>, NotFound>> Find(
        [FromRoute] Guid id, [FromServices] ISubjectRequestQuery query, CancellationToken ct) =>
        await query.Find(id, ct) is { } found ? TypedResults.Ok(found) : TypedResults.NotFound();

    private static async Task<Results<Created, UnauthorizedHttpResult, ValidationProblem, NotFound<ProblemDetails>, Conflict<ProblemDetails>>> Open(
        [FromBody] CreateSubjectRequestDto input, [FromServices] ISender sender, HttpContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var actorId = context.User.GetSubjectId();
        if (string.IsNullOrWhiteSpace(actorId))
        {
            return TypedResults.Unauthorized();
        }

        var result = await sender.Send(new OpenSubjectRequestCommand(input, actorId), ct);
        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Created(new Uri($"/api/v1/privacy/subject-requests/{input.Id:D}", UriKind.Relative)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            ResultStatus.NotFound => result.ToNotFound(),
            ResultStatus.Conflict => result.ToConflict(),
            _ => throw new InvalidOperationException("Unexpected data-subject request result."),
        };
    }

    private static async Task<Results<NoContent, UnauthorizedHttpResult, ValidationProblem, NotFound<ProblemDetails>, Conflict<ProblemDetails>>> VerifyIdentity(
        [FromRoute] Guid id, [FromBody] VerifySubjectIdentityDto input, [FromServices] ISender sender, HttpContext context, CancellationToken ct) =>
        await Send(context, actorId => sender.Send(new VerifySubjectIdentityCommand(id, input, actorId), ct));

    private static async Task<Results<NoContent, UnauthorizedHttpResult, ValidationProblem, NotFound<ProblemDetails>, Conflict<ProblemDetails>>> Reject(
        [FromRoute] Guid id, [FromBody] RejectSubjectRequestDto input, [FromServices] ISender sender, HttpContext context, CancellationToken ct) =>
        await Send(context, actorId => sender.Send(new RejectSubjectRequestCommand(id, input, actorId), ct));

    private static async Task<Results<NoContent, UnauthorizedHttpResult, ValidationProblem, NotFound<ProblemDetails>, Conflict<ProblemDetails>>> RequestErasure(
        [FromRoute] Guid id, [FromServices] ISender sender, HttpContext context, CancellationToken ct) =>
        await Send(context, actorId => sender.Send(new RequestSubjectErasureCommand(id, actorId), ct));

    private static async Task<Results<NoContent, UnauthorizedHttpResult, ValidationProblem, NotFound<ProblemDetails>, Conflict<ProblemDetails>>> ApproveErasure(
        [FromRoute] Guid id, [FromServices] ISender sender, HttpContext context, CancellationToken ct) =>
        await Send(context, actorId => sender.Send(new ApproveSubjectErasureCommand(id, actorId), ct));

    private static async Task<Results<Ok<GetSubjectAccessExportDto>, UnauthorizedHttpResult, NotFound<ProblemDetails>, Conflict<ProblemDetails>>> Export(
        [FromRoute] Guid id, [FromServices] ISender sender, HttpContext context, CancellationToken ct)
    {
        var actorId = context.User.GetSubjectId();
        if (string.IsNullOrWhiteSpace(actorId))
        {
            return TypedResults.Unauthorized();
        }

        var result = await sender.Send(new DeliverSubjectAccessExportCommand(id, actorId), ct);
        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(result.Value),
            ResultStatus.NotFound => result.ToNotFound(),
            ResultStatus.Conflict => result.ToConflict(),
            _ => throw new InvalidOperationException("Unexpected data-subject export result."),
        };
    }

    private static async Task<Results<NoContent, UnauthorizedHttpResult, ValidationProblem, NotFound<ProblemDetails>, Conflict<ProblemDetails>>> Send(
        HttpContext context, Func<string, ValueTask<Result>> send)
    {
        var actorId = context.User.GetSubjectId();
        if (string.IsNullOrWhiteSpace(actorId))
        {
            return TypedResults.Unauthorized();
        }

        var result = await send(actorId);
        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.NoContent(),
            ResultStatus.Invalid => result.ToValidationProblem(),
            ResultStatus.NotFound => result.ToNotFound(),
            ResultStatus.Conflict => result.ToConflict(),
            _ => throw new InvalidOperationException("Unexpected data-subject request result."),
        };
    }
}
