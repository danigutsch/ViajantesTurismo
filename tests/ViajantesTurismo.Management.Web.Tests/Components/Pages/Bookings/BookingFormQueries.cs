using AngleSharp.Dom;
using Microsoft.AspNetCore.Components;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

/// <summary>Finds parts of a rendered booking form.</summary>
internal static class BookingFormQueries
{
    /// <summary>The card titled "Price Breakdown"; throws when the form shows none.</summary>
    public static IElement PriceBreakdownCard<T>(this IRenderedComponent<T> cut)
        where T : IComponent =>
        cut.FindAll(".card").First(card => card.TextContent.Contains("Price Breakdown", StringComparison.Ordinal));
}
