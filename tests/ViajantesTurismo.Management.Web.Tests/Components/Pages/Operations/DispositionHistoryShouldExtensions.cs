using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>Assertions on the disposition history page.</summary>
internal static class DispositionHistoryShouldExtensions
{
    /// <summary>Asserts that the session is told so and is left with no form and no button.</summary>
    public static void ShouldHaveNoOperations(this IRenderedComponent<DispositionHistory> page)
    {
        page.Find("[role='alert']").TextContent.ShouldBe("Disposition history operations are unavailable for this session.");
        page.FindAll("button").ShouldBeEmpty();
        page.FindAll("form").ShouldBeEmpty();
    }
}
