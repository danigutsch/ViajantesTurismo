namespace ViajantesTurismo.Management.Web.Tests.Components.Pages;

/// <summary>Assertions on a page instance that was given a new address.</summary>
internal static class ReusedPageShouldExtensions
{
    /// <summary>Asserts the page comes to show <paramref name="current" /> and no longer shows <paramref name="replaced" />.</summary>
    public static void ShouldShowInsteadOf<TComponent>(this IRenderedComponent<TComponent> page, string current, string replaced)
        where TComponent : Microsoft.AspNetCore.Components.IComponent
    {
        page.WaitForAssertion(() => page.Markup.ShouldContain(current, StringComparison.Ordinal));
        page.Markup.ShouldNotContain(replaced, StringComparison.Ordinal);
    }
}
