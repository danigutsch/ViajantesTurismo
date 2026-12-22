using AngleSharp.Dom;
using ViajantesTurismo.Management.Web.Components.Pages.Customers;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers;

/// <summary>Assertions about the customer details page.</summary>
internal static class CustomerDetailsAssertions
{
    /// <summary>Asserts that the card with the title shows every text.</summary>
    public static void ShouldShowInCard(this IRenderedComponent<Details> cut, string title, params string[] texts)
    {
        var card = cut.Find($"div.card:has(h5:contains('{title}'))");
        foreach (var text in texts)
        {
            card.TextContent.ShouldContain(text, StringComparison.Ordinal);
        }
    }

    /// <summary>Asserts that the page has a link to the address with the text and returns the link.</summary>
    public static IElement ShouldLinkTo(this IRenderedComponent<Details> cut, string href, string text)
    {
        var link = cut.Find($"a[href='{href}']");
        link.TextContent.ShouldBe(text);
        return link;
    }

    /// <summary>Asserts that the page links to an external profile in a new tab.</summary>
    public static void ShouldLinkToProfile(this IRenderedComponent<Details> cut, string href, string handle)
    {
        var link = cut.ShouldLinkTo(href, handle);
        link.GetAttribute("target").ShouldBe("_blank");
    }

    /// <summary>Waits until the new booking form is still open and shows the message.</summary>
    public static async Task ShouldKeepBookingFormWithMessage(this IRenderedComponent<Details> cut, string message) =>
        await cut.WaitForAssertionAsync(() =>
        {
            cut.Markup.ShouldContain(message, StringComparison.Ordinal);
            cut.Markup.ShouldContain("Create New Booking", StringComparison.Ordinal);
        });
}
