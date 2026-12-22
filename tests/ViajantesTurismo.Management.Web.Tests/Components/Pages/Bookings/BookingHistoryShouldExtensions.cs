using ViajantesTurismo.Management.Web.Components.Pages.Bookings;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

/// <summary>Assertions on the booking history page.</summary>
internal static class BookingHistoryShouldExtensions
{
    /// <summary>Asserts the history shows its one alert telling the reader the bookings could not be loaded.</summary>
    public static void ShouldSayBookingsCouldNotBeLoaded(this IRenderedComponent<BookingHistory> cut)
    {
        cut.Find("[role='alert']").TextContent.ShouldBe("We couldn't load bookings right now. Please try again.");
    }
}
