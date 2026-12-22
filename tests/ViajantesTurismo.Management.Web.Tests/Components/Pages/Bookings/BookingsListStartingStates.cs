namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

/// <summary>Named starting states of the bookings list.</summary>
internal static class BookingsListStartingStates
{
    /// <summary>One booking of "Tour 1" for "Customer 1" with no companion, no discount and no other detail set.</summary>
    public static GetBookingDto[] OnePlainBooking() =>
        [BuildBookingDto(tourName: "Tour 1", customerName: "Customer 1")];
}
