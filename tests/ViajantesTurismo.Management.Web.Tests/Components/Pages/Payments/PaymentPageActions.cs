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

    /// <summary>Renders the finances page and waits until the loaded history offers to approve its terms.</summary>
    public static IRenderedComponent<Finances> OpenFinancesAwaitingApproval(this BunitContext context, Guid bookingId)
    {
        var page = context.Render<Finances>(parameters => parameters.Add(value => value.BookingId, bookingId));
        page.WaitForAssertion(() => PaymentPageAuthentication.ReviewButtons(page, "Approve terms").ShouldNotBeEmpty());
        return page;
    }

    /// <summary>Renders the instructions page and waits until the loaded revision offers to approve its summary.</summary>
    public static IRenderedComponent<Instructions> OpenInstructionsAwaitingApproval(this BunitContext context, Guid bookingId)
    {
        var page = context.Render<Instructions>(parameters => parameters.Add(value => value.BookingId, bookingId));
        page.WaitForAssertion(() => PaymentPageAuthentication.ReviewButtons(page, "Approve summary").ShouldNotBeEmpty());
        return page;
    }

    /// <summary>Renders the instructions page and waits until it shows the element.</summary>
    public static IRenderedComponent<Instructions> OpenInstructions(this BunitContext context, Guid bookingId, string selector)
    {
        var page = context.Render<Instructions>(parameters => parameters.Add(value => value.BookingId, bookingId));
        page.WaitForAssertion(() => page.Find(selector));
        return page;
    }

    /// <summary>Checks every confirmation box of the confirmation section and presses its single Confirm button.</summary>
    public static void ConfirmSection<TComponent>(this IRenderedComponent<TComponent> page, string sectionLabelledBy)
        where TComponent : Microsoft.AspNetCore.Components.IComponent
    {
        var checkboxes = $"section[aria-labelledby='{sectionLabelledBy}'] input[type=checkbox]";
        for (var index = 0; index < page.FindAll(checkboxes).Count; index++)
        {
            page.FindAll(checkboxes)[index].Change(true);
        }

        page.FindAll($"section[aria-labelledby='{sectionLabelledBy}'] button")
            .ShouldHaveSingleItem(item => item.TextContent.StartsWith("Confirm ", StringComparison.Ordinal)).Click();
    }
}
