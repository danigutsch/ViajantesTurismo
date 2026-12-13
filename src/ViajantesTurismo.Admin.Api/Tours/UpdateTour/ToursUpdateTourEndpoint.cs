using SharedKernel.HttpCaching.AspNetCore;
using SharedKernel.Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using SharedKernel.OpenApi;
using ViajantesTurismo.Admin.Application.Tours.UpdateTour;
using ViajantesTurismo.Admin.Contracts.Application;
using SharedKernel.Results;
using SharedKernel.Results.AspNet;

namespace ViajantesTurismo.Admin.Api.Tours.UpdateTour;

/// <summary>
/// Maps the tour update endpoint as its own vertical slice.
/// </summary>
internal static class ToursUpdateTourEndpoint
{
    /// <summary>
    /// Maps the tour update endpoint to the tours route group.
    /// </summary>
    /// <param name="toursGroup">The tours route group.</param>
    public static void MapUpdateTourEndpoint(this RouteGroupBuilder toursGroup)
    {
        ArgumentNullException.ThrowIfNull(toursGroup);

        toursGroup.MapPut("/{id:guid}", UpdateTour)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(AdminAuthorization.TourWrite)
            .WithIfMatchPrecondition()
            .WithAdminMetadata("UpdateTour", "Updates an existing tour.",
                "Updates an existing tour when If-Match names the entity tag of its latest read.");
    }

    private static async Task<Results<NoContent, NotFound<ProblemDetails>, ValidationProblem, Conflict<ProblemDetails>, ProblemHttpResult>> UpdateTour(
        Guid id,
        [FromBody] UpdateTourDto tourDto,
        [FromServices] ISender sender,
        HttpContext context,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tourDto);

        if (!IfMatchCondition.TryRead(context.Request, out var ifMatch, out var problem))
        {
            return problem;
        }

        var command = new UpdateTourCommand(
            id,
            ifMatch.Matches,
            tourDto.Identifier,
            tourDto.Name,
            tourDto.StartDate,
            tourDto.EndDate,
            tourDto.Price,
            tourDto.SingleRoomSupplementPrice,
            tourDto.RegularBikePrice,
            tourDto.EBikePrice,
            tourDto.Currency,
            [.. tourDto.IncludedServices],
            tourDto.MinCustomers,
            tourDto.MaxCustomers);

        var result = await sender.Send(command, ct);

        return result.IsSuccess
            ? TypedResults.NoContent()
            : result.Status switch
            {
                ResultStatus.NotFound => result.ToNotFound(),
                ResultStatus.Conflict when result.ErrorDetails is { Code: ResultErrorCodes.ConcurrencyConflict } => PreconditionProblems.Failed(),
                ResultStatus.Conflict => result.ToConflict(),
                ResultStatus.Invalid => result.ToValidationProblem(),
                _ => throw new InvalidOperationException($"Unsupported result status '{result.Status}' for update tour endpoint.")
            };
    }
}
