using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Bookings.UpdateBookingDetails;

/// <summary>
/// Handles updating a booking's details. A change of the companion is refused while a disposition hold restrains a
/// document generated for the booking; the hold is checked only when the companion would change.
/// </summary>
public sealed class UpdateBookingDetailsCommandHandler(
    ITourStore tourStore,
    ICustomerStore customerStore,
    BookingDocumentHolds documentHolds,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateBookingDetailsCommand, Result>
{
    /// <summary>
    /// Handles the UpdateBookingDetailsCommand and returns the result.
    /// </summary>
    /// <param name="command">The command containing the booking details update data.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Result indicating success or failure.</returns>
    public async ValueTask<Result> Handle(UpdateBookingDetailsCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var tour = await tourStore.GetByBookingId(command.BookingId, ct);
        if (tour is null)
        {
            return BookingErrors.BookingNotFound();
        }

        if (command.CompanionCustomerId.HasValue)
        {
            var companion = await customerStore.GetById(command.CompanionCustomerId.Value, ct);
            if (companion is null)
            {
                return CustomerErrors.CustomerNotFound();
            }

            var bookable = companion.CheckBookable();
            if (bookable.IsFailure)
            {
                return bookable;
            }
        }

        var documentsUnderHold = tour.ChangesBookingTravelers(command.BookingId, command.CompanionCustomerId)
            && await documentHolds.AnyHeld(command.BookingId, ct);
        var result = tour.UpdateBookingDetails(
            command.BookingId,
            BookingMapper.MapToRoomType(command.RoomType),
            BookingMapper.MapToBikeType(command.PrincipalBikeType),
            command.CompanionCustomerId,
            command.CompanionBikeType.HasValue ? BookingMapper.MapToBikeType(command.CompanionBikeType.Value) : null,
            documentsUnderHold);

        if (result.IsFailure)
        {
            return result;
        }

        await unitOfWork.SaveEntities(ct);

        return Result.Ok();
    }
}
