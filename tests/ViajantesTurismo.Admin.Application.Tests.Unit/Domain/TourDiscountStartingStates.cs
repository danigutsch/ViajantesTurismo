using ViajantesTurismo.Admin.Domain.Shared;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain;

/// <summary>Named starting states for the tests of a booking discount.</summary>
internal static class TourDiscountStartingStates
{
    /// <summary>A tour with one pending booking of a regular bike in a double-occupancy room, and no discount.</summary>
    public static (Tour Tour, Booking Booking) TourWithPendingDoubleRoomBooking() =>
        BookingDomainTestDataFactory.CreateTourWithSingleBooking(
            new SingleBookingOptions(BikeType: BikeType.Regular, RoomType: RoomType.DoubleOccupancy),
            "Failed to create booking for discount test setup.");
}
