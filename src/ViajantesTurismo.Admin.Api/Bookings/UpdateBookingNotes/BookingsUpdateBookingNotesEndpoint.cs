using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using SharedKernel.Mediator;
using SharedKernel.Results.AspNet;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Application.Bookings.UpdateBookingNotes;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Api.Bookings.UpdateBookingNotes;

/// <summary>Endpoint for updating the notes of a booking.</summary>
internal static class BookingsUpdateBookingNotesEndpoint
{
    /// <summary>Maps the endpoint for updating the notes of a booking onto the bookings group.</summary>
    public static void MapUpdateBookingNotesEndpoint(this RouteGroupBuilder bookingsGroup)
    {
        ArgumentNullException.ThrowIfNull(bookingsGroup);

        bookingsGroup.MapPatch("/{id:guid}/notes", UpdateBookingNotes)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(AdminAuthorization.BookingWrite)
            .WithAdminMetadata("UpdateBookingNotes", "Updates the notes of a booking.", "Updates booking notes.");
    }

    private static async Task<Results<Ok<GetBookingDto>, NotFound<ProblemDetails>, ValidationProblem>> UpdateBookingNotes(
        [FromRoute] Guid id,
        [FromBody] UpdateBookingNotesDto dto,
        [FromServices] ISender sender,
        [FromServices] IQueryService queryService,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dto);

        var command = new UpdateBookingNotesCommand(id, dto.Notes);

        var result = await sender.Send(command, ct);

        return await AdminEndpointResults.MatchNotFoundValidationBookingResponse<Results<Ok<GetBookingDto>, NotFound<ProblemDetails>, ValidationProblem>>(
            result,
            id,
            queryService,
            booking => TypedResults.Ok(booking),
            () => BookingErrors.BookingNotFound().ToNotFound(),
            () => result.ToValidationProblem(),
            ct);
    }
}
