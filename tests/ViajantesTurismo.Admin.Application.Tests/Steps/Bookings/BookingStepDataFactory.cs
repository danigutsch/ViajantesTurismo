using ViajantesTurismo.Admin.Domain.Shared;

namespace ViajantesTurismo.Admin.Application.Tests.Steps.Bookings;

/// <summary>Builds valid and deliberately invalid booking domain objects for behavior-test steps.</summary>
internal static class BookingStepDataFactory
{
    /// <summary>Creates a principal booking customer with a default regular bike, failing test setup if creation fails.</summary>
    public static BookingCustomer CreatePrincipalCustomer(decimal bikePrice = 100m, BikeType bikeType = BikeType.Regular)
    {
        var result = BookingCustomer.Create(Guid.CreateVersion7(), bikeType, bikePrice);
        result.IsSuccess.ShouldBeTrue("Failed to create principal customer for test setup.");
        return result.Value;
    }

    /// <summary>Creates a companion booking customer with a default e-bike, failing test setup if creation fails.</summary>
    public static BookingCustomer CreateCompanionCustomer(decimal bikePrice = 200m, BikeType bikeType = BikeType.EBike)
    {
        var result = BookingCustomer.Create(Guid.CreateVersion7(), bikeType, bikePrice);
        result.IsSuccess.ShouldBeTrue("Failed to create companion customer for test setup.");
        return result.Value;
    }

    /// <summary>Creates an undiscounted booking from the parts a case is about.</summary>
    public static Result<Booking> Create(
        decimal basePrice = 1000m,
        RoomType room = RoomType.SingleOccupancy,
        decimal roomCost = 0m,
        BookingCustomer? principal = null,
        BookingCustomer? companion = null,
        string? notes = null) =>
        Booking.Create(
            new BookingRegistration(Guid.CreateVersion7(), Guid.CreateVersion7(), TourContext.BookedAt),
            basePrice,
            new BookingRoom(room, roomCost),
            principal ?? CreatePrincipalCustomer(),
            companion,
            Discount.Create(DiscountType.None, 0m, null).Value,
            notes);
}
