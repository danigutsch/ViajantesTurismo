using PublicContent = ViajantesTurismo.Management.Web.Components.Pages.Catalog.PublicContent;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Assertions on what the content editor shows.</summary>
internal static class PublicContentShouldExtensions
{
    /// <summary>Asserts the editor confirms that the content was saved.</summary>
    public static void ShouldShowSaveConfirmation(this IRenderedComponent<PublicContent> cut) =>
        cut.Markup.ShouldContain("Public content saved", StringComparison.Ordinal);

    /// <summary>Asserts the editor does not confirm a save.</summary>
    public static void ShouldNotShowSaveConfirmation(this IRenderedComponent<PublicContent> cut) =>
        cut.Markup.ShouldNotContain("Public content saved", StringComparison.Ordinal);

    /// <summary>Asserts the editor says the target language holds a starter draft copied from the source.</summary>
    public static void ShouldShowStarterDraftNotice(this IRenderedComponent<PublicContent> cut) =>
        cut.Markup.ShouldContain("Starter draft copied from source content", StringComparison.Ordinal);

    /// <summary>Asserts the editor shows no starter draft notice.</summary>
    public static void ShouldNotShowStarterDraftNotice(this IRenderedComponent<PublicContent> cut) =>
        cut.Markup.ShouldNotContain("Starter draft copied from source content", StringComparison.Ordinal);

    /// <summary>Asserts the error summary can take focus and its first link leads to the field <paramref name="fieldId" />.</summary>
    public static void ShouldSummarizeErrorsWithLinkTo(this IRenderedComponent<PublicContent> cut, string fieldId)
    {
        cut.Find("#error-summary").GetAttribute("tabindex").ShouldBe("-1");
        cut.Find("#error-summary a").GetAttribute("href").ShouldNotBeNull().ShouldEndWith($"#{fieldId}", StringComparison.Ordinal);
    }
}
