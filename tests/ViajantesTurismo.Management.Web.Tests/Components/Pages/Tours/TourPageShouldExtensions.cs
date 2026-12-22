using Microsoft.AspNetCore.Components;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Tours;

/// <summary>Expectations that the tour pages share.</summary>
internal static class TourPageShouldExtensions
{
    /// <summary>The first badge of the color contains the text.</summary>
    public static void ShouldShowBadge<T>(this IRenderedComponent<T> cut, string color, string text)
        where T : IComponent
    {
        var badge = cut.Find($"span.badge.{color}");
        badge.TextContent.ShouldContain(text, StringComparison.Ordinal);
    }

    /// <summary>The page shows none of the hostile server text that the tests make the API return.</summary>
    public static void ShouldNotShowTheHostileServerText<T>(this IRenderedComponent<T> cut)
        where T : IComponent
    {
        cut.Markup.ShouldNotContain("alert(1)", StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("Secret.cs", StringComparison.Ordinal);
    }

    /// <summary>The page shows every amount formatted in the currency.</summary>
    public static void ShouldShowPrices<T>(this IRenderedComponent<T> cut, string currency, params decimal[] amounts)
        where T : IComponent
    {
        foreach (var amount in amounts)
        {
            cut.Markup.ShouldContain(MoneyText.Of(amount, currency), StringComparison.Ordinal);
        }
    }
}
