using ViajantesTurismo.Admin.Domain.Customers;
using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Bookings.CreateBooking;

/// <summary>
/// Handles the creation of a new booking with application-level validation.
/// </summary>
public sealed class CreateBookingCommandHandler(
    ITourStore tourStore,
    ICustomerStore customerStore,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CreateBookingCommand, Result<Guid>>
{
    /// <summary>
    /// Handles the CreateBookingCommand and returns the ID of the created booking.
    /// </summary>
    /// <param name="command">The command containing booking data.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Result containing the booking ID if successful, or validation errors.</returns>
    public async ValueTask<Result<Guid>> Handle(CreateBookingCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var tour = await tourStore.GetById(command.TourId, ct);
        if (tour is null)
        {
            return TourErrors.TourNotFound().ConvertError<Guid>();
        }

        var principalBookable = await CheckBookable(command.PrincipalCustomerId, ct);
        if (principalBookable.IsFailure)
        {
            return principalBookable.ConvertError<Guid>();
        }

        if (command.CompanionCustomerId.HasValue)
        {
            var companionBookable = await CheckBookable(command.CompanionCustomerId.Value, ct);
            if (companionBookable.IsFailure)
            {
                return companionBookable.ConvertError<Guid>();
            }
        }

        var result = tour.AddBooking(command.BookingId, new TourBookingRequest(
            new BookingTravelers(
                command.PrincipalCustomerId,
                BookingMapper.MapToBikeType(command.PrincipalBikeType),
                command.CompanionCustomerId,
                command.CompanionBikeType.HasValue
                    ? BookingMapper.MapToBikeType(command.CompanionBikeType.Value)
                    : null),
            BookingMapper.MapToRoomType(command.RoomType),
            new BookingDiscountDefinition(
                BookingMapper.MapToDiscountType(command.DiscountType),
                command.DiscountAmount,
                command.DiscountReason),
            command.Notes), timeProvider.GetUtcNow().UtcDateTime);

        if (!result.IsSuccess)
        {
            return result.ConvertError<Booking, Guid>();
        }

        await unitOfWork.SaveEntities(ct);

        return Result.Ok(result.Value.Id);
    }

    private async Task<Result> CheckBookable(Guid customerId, CancellationToken ct)
    {
        var customer = await customerStore.GetById(customerId, ct);
        return customer is null ? CustomerErrors.CustomerNotFound() : customer.CheckBookable();
    }
}
