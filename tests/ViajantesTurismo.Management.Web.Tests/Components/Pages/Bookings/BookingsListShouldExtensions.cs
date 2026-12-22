namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

/// <summary>Assertions on the bookings list.</summary>
internal static class BookingsListShouldExtensions
{
    /// <summary>Asserts the list shows its "No bookings found" information message.</summary>
    public static void ShouldSayNoBookingsFound(this IRenderedComponent<BookingsList> cut)
    {
        var alert = cut.Find(".alert.alert-info");
        alert.TextContent.ShouldContain("No bookings found", StringComparison.Ordinal);
    }
}
