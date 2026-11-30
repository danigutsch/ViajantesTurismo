using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Names the customers a booking document is generated for, so each revision records its travelers.</summary>
internal static class BookingDocumentTravelers
{
    /// <summary>Returns the principal traveler of the booking, followed by the companion when the booking has one.</summary>
    public static IReadOnlyList<Guid> Of(GetBookingDto booking)
    {
        ArgumentNullException.ThrowIfNull(booking);
        return booking.CompanionId is { } companionId ? [booking.CustomerId, companionId] : [booking.CustomerId];
    }
}
