using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using SharedKernel.AspNetCore.Authentication;
using SharedKernel.Mediator;
using SharedKernel.Results;
using SharedKernel.Results.AspNet;
using ViajantesTurismo.Admin.Application.Branding;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Operations;

/// <summary>Maps the Admin-only, audited recovery of the local Branding projection.</summary>
internal static class BrandingRecoveryEndpoints
{
    /// <summary>Registers the recovery state read and the confirmed begin and reseed authorization actions.</summary>
    /// <param name="app">The Admin API under configuration.</param>
    public static void MapBrandingRecoveryEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var operations = app.MapOperationsGroup(AdminAuthorization.BrandingRecovery);
        operations.MapGet("/branding-recovery", Get)
            .WithAdminMetadata("GetBrandingProjectionRecovery",
                "Reads whether the Admin Branding projection is fenced for recovery, its watermark and any pending reseed authorization.",
                "Gets Branding projection recovery state.");
        operations.MapPost("/branding-recovery/begin", Begin)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .Produces(StatusCodes.Status429TooManyRequests)
            .WithAdminMetadata("BeginBrandingProjectionRecovery",
                "Fences the Admin Branding projection for recovery as a confirmed and audited action. Resending the same request is safe.",
                "Begins Branding projection recovery.");
        operations.MapPost("/branding-recovery/reseed-authorization", AuthorizeReseed)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .Produces(StatusCodes.Status429TooManyRequests)
            .WithAdminMetadata("AuthorizeBrandingReseed",
                "Authorizes the one reseed event that ends Branding projection recovery as a confirmed and audited action. Resending the same request is safe.",
                "Authorizes a Branding reseed.");
    }

    private static async Task<Ok<GetBrandingProjectionRecoveryDto>> Get(
        [FromServices] BrandingProjectionRecoveryReader reader,
        CancellationToken ct) =>
        TypedResults.Ok(await reader.Read(ct));

    private static async Task<Results<NoContent, UnauthorizedHttpResult, ValidationProblem, Conflict<ProblemDetails>>> Begin(
        [FromBody] CreateBrandingProjectionRecoveryDto input, [FromServices] ISender sender, HttpContext context, CancellationToken ct)
    {
        var actorId = context.User.GetSubjectId();
        if (string.IsNullOrWhiteSpace(actorId))
        {
            return TypedResults.Unauthorized();
        }

        return ToResponse(await sender.Send(new BeginBrandingProjectionRecoveryCommand(input, actorId), ct));
    }

    private static async Task<Results<NoContent, UnauthorizedHttpResult, ValidationProblem, Conflict<ProblemDetails>>> AuthorizeReseed(
        [FromBody] CreateBrandingReseedAuthorizationDto input, [FromServices] ISender sender, HttpContext context, CancellationToken ct)
    {
        var actorId = context.User.GetSubjectId();
        if (string.IsNullOrWhiteSpace(actorId))
        {
            return TypedResults.Unauthorized();
        }

        return ToResponse(await sender.Send(new AuthorizeBrandingReseedCommand(input, actorId), ct));
    }

    private static Results<NoContent, UnauthorizedHttpResult, ValidationProblem, Conflict<ProblemDetails>> ToResponse(Result result) =>
        result.Status switch
        {
            ResultStatus.Ok => TypedResults.NoContent(),
            ResultStatus.Invalid => result.ToValidationProblem(),
            ResultStatus.Conflict => result.ToConflict(),
            _ => throw new InvalidOperationException("Unexpected Branding recovery result.")
        };
}
