namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

/// <summary>Named starting states of the fake booking store.</summary>
internal static class BookingStoreExtensions
{
    /// <summary>Stores one booking for each status, in the given order.</summary>
    public static void AddBookingsWithStatuses(this FakeBookingsApiClient bookings, params BookingStatusDto[] statuses)
    {
        foreach (var status in statuses)
        {
            bookings.AddBooking(BuildBookingDto(status: status));
        }
    }
}
