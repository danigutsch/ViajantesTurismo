using ViajantesTurismo.Management.Web.Components.Pages.Payments;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Payments;

/// <summary>Stores a booking and opens its payment pages.</summary>
internal static class PaymentPageActions
{
    /// <summary>Stores a booking in euros and returns it.</summary>
    public static GetBookingDto AddEuroBooking(this FakeBookingsApiClient bookings)
    {
        var booking = BuildBookingDto(currency: "EUR");
        bookings.AddBooking(booking);
        return booking;
    }

    /// <summary>Renders the finances page and waits until it shows the element.</summary>
    public static IRenderedComponent<Finances> OpenFinances(this BunitContext context, Guid bookingId, string selector)
    {
        var page = context.Render<Finances>(parameters => parameters.Add(value => value.BookingId, bookingId));
        page.WaitForAssertion(() => page.Find(selector));
        return page;
    }

    /// <summary>Renders the instructions page and waits until it shows the element.</summary>
    public static IRenderedComponent<Instructions> OpenInstructions(this BunitContext context, Guid bookingId, string selector)
    {
        var page = context.Render<Instructions>(parameters => parameters.Add(value => value.BookingId, bookingId));
        page.WaitForAssertion(() => page.Find(selector));
        return page;
    }
}
