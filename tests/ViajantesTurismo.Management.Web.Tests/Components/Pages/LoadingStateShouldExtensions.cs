namespace ViajantesTurismo.Management.Web.Tests.Components.Pages;

/// <summary>Assertions on a page that waits for its data.</summary>
internal static class LoadingStateShouldExtensions
{
    /// <summary>
    /// Asserts that <paramref name="whileLoading" />, the markup read before the data arrived, showed <paramref name="loading" />
    /// and not <paramref name="content" />, and that the page then shows the content instead of the loading text.
    /// </summary>
    public static void ShouldReplaceLoadingWith<TComponent>(
        this IRenderedComponent<TComponent> page,
        string whileLoading,
        string loading,
        string content,
        StringComparison contentComparison = StringComparison.Ordinal)
        where TComponent : Microsoft.AspNetCore.Components.IComponent
    {
        whileLoading.ShouldContain(loading, StringComparison.Ordinal);
        whileLoading.ShouldNotContain(content, contentComparison);
        page.WaitForAssertion(() => page.Markup.ShouldContain(content, contentComparison));
        page.Markup.ShouldNotContain(loading, StringComparison.Ordinal);
    }
}
