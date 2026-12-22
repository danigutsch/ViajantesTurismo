using ViajantesTurismo.Admin.Domain.Shared;

namespace ViajantesTurismo.Admin.Application.Tests.Context;

/// <summary>Booking requests that start from one rider on a regular bike in a double room without discount.</summary>
public static class BookingRequests
{
    /// <summary>Builds a request; a step names only what its case changes.</summary>
    public static TourBookingRequest For(
        Guid? customerId = null,
        BikeType bike = BikeType.Regular,
        RoomType room = RoomType.DoubleOccupancy,
        Guid? companionId = null,
        BikeType? companionBike = null,
        DiscountType discount = DiscountType.None,
        decimal discountAmount = 0m,
        string? reason = null,
        string? notes = null) =>
        new(customerId ?? Guid.CreateVersion7(), bike, room, discount, companionId, companionBike, discountAmount, reason, notes);
}
