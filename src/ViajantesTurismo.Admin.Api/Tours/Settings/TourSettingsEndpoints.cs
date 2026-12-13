using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using SharedKernel.Mediator;
using SharedKernel.Results;
using SharedKernel.Results.AspNet;
using ViajantesTurismo.Admin.Application.Tours.Settings;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Tours.Settings;

/// <summary>Maps the company-wide choices for new tours.</summary>
internal static class TourSettingsEndpoints
{
    /// <summary>Maps the settings routes into the tours group; everyone who reads tours can read them and only Admins change them.</summary>
    /// <param name="toursGroup">The tours route group.</param>
    public static void MapTourSettingsEndpoints(this RouteGroupBuilder toursGroup)
    {
        ArgumentNullException.ThrowIfNull(toursGroup);

        toursGroup.MapGet("/settings", Read)
            .RequireAuthorization(AdminAuthorization.TourRead)
            .WithAdminMetadata("GetTourSettings", "Reads the company-wide choices for new tours.", "Gets the tour settings.");

        toursGroup.MapPut("/settings", Update)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(AdminAuthorization.TourSettingsWrite)
            .Produces(StatusCodes.Status429TooManyRequests)
            .WithAdminMetadata("UpdateTourSettings",
                "Changes the company-wide choices for new tours. Tours that already exist keep their currency.", "Updates the tour settings.");
    }

    private static async Task<Ok<GetTourSettingsDto>> Read([FromServices] ITourSettingsQuery query, CancellationToken ct) =>
        TypedResults.Ok(await query.Read(ct));

    private static async Task<Results<NoContent, ValidationProblem, Conflict<ProblemDetails>>> Update(
        [FromBody] UpdateTourSettingsDto input, [FromServices] ISender sender, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var result = await sender.Send(new UpdateTourSettingsCommand(input.DefaultCurrency), ct);
        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.NoContent(),
            ResultStatus.Invalid => result.ToValidationProblem(),
            ResultStatus.Conflict => result.ToConflict(),
            _ => throw new InvalidOperationException("Unexpected tour settings result."),
        };
    }
}
