using AngleSharp.Dom;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>Finds the buttons of a page's pager by their exact label.</summary>
internal static class PagerPageDriver
{
    /// <summary>Finds the single button in a <c>nav</c> element whose text is exactly <paramref name="label"/>.</summary>
    public static IElement NavButton<TComponent>(this IRenderedComponent<TComponent> page, string label)
        where TComponent : Microsoft.AspNetCore.Components.IComponent =>
        page.FindAll("nav button").ShouldHaveSingleItem(button => button.TextContent == label);
}
