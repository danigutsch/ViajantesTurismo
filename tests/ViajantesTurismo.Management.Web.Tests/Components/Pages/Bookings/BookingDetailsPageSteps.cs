using AngleSharp.Dom;
using Details = ViajantesTurismo.Management.Web.Components.Pages.Bookings.Details;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

/// <summary>Opens and reads the booking details page.</summary>
internal static class BookingDetailsPageSteps
{
    /// <summary>Renders the page and waits for its heading.</summary>
    public static IRenderedComponent<Details> ShowBookingDetails(this BunitContext context, Guid bookingId)
    {
        var cut = context.Render<Details>(parameters => parameters.Add(page => page.Id, bookingId));
        cut.WaitForAssertion(() => cut.Find("h1"));
        return cut;
    }

    /// <summary>Renders the page and awaits its heading.</summary>
    public static async Task<IRenderedComponent<Details>> OpenBookingDetails(this BunitContext context, Guid bookingId)
    {
        var cut = context.Render<Details>(parameters => parameters.Add(page => page.Id, bookingId));
        await cut.WaitForAssertionAsync(() => cut.Find("h1"));
        return cut;
    }

    /// <summary>The only button that generates a contract draft.</summary>
    public static IElement GenerateContractDraftButton(this IRenderedComponent<Details> cut) =>
        cut.FindAll("button").ShouldHaveSingleItem(button =>
            button.TextContent.Contains("Generate contract draft", StringComparison.Ordinal));

    /// <summary>The value listed under the only term with the given text.</summary>
    public static IElement DefinitionOf(this IRenderedComponent<Details> cut, string term) =>
        cut.FindAll("dt").ShouldHaveSingleItem(item => item.TextContent.Trim() == term).NextElementSibling.ShouldNotBeNull();
}
