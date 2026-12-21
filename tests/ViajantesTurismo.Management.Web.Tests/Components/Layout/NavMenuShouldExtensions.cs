using ViajantesTurismo.Management.Web.Components.Layout;

namespace ViajantesTurismo.Management.Web.Tests.Components.Layout;

/// <summary>Assertions on the entries of the navigation menu.</summary>
internal static class NavMenuShouldExtensions
{
    /// <summary>Asserts the first link matching <paramref name="selector" /> reads <paramref name="text" /> and carries <paramref name="icon" />.</summary>
    public static void ShouldOfferLink(this IRenderedComponent<NavMenu> menu, string selector, string text, string icon)
    {
        var link = menu.Find(selector);
        link.TextContent.ShouldContain(text, StringComparison.Ordinal);
        link.InnerHtml.ShouldContain(icon, StringComparison.Ordinal);
    }

    /// <summary>Asserts no link goes to any of <paramref name="hrefs" />.</summary>
    public static void ShouldNotOfferLinksTo(this IRenderedComponent<NavMenu> menu, params string[] hrefs)
    {
        foreach (var href in hrefs)
        {
            menu.FindAll($"a[href='{href}']").ShouldBeEmpty();
        }
    }
}
