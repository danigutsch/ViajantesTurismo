using ViajantesTurismo.Management.Web.Components.Pages;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages;

/// <summary>Assertions on the dashboard.</summary>
internal static class HomeShouldExtensions
{
    /// <summary>Asserts the card titled <paramref name="title" /> describes itself and carries its icon.</summary>
    public static void ShouldShowCard(this IRenderedComponent<Home> page, string title, string description, string icon)
    {
        var card = page.FindAll(".card").First(c => c.TextContent.Contains(title, StringComparison.Ordinal));
        card.TextContent.ShouldContain(description, StringComparison.Ordinal);
        card.InnerHtml.ShouldContain(icon, StringComparison.Ordinal);
    }

    /// <summary>Asserts the link to <paramref name="href" /> reads <paramref name="text" /> and is styled with <paramref name="cssClass" />.</summary>
    public static void ShouldOfferButton(this IRenderedComponent<Home> page, string href, string text, string cssClass)
    {
        var link = page.Find($"a[href='{href}']");
        link.TextContent.ShouldContain(text, StringComparison.Ordinal);
        link.ClassName.ShouldContain(cssClass, StringComparison.Ordinal);
    }
}
