using ReviewImageAccessibility = ViajantesTurismo.Management.Web.Components.Pages.Catalog.ReviewImageAccessibility;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Assertions on what the accessibility review page shows.</summary>
internal static class ReviewImageAccessibilityShouldExtensions
{
    /// <summary>Asserts the page shows no alert and confirms that the accessibility text was approved.</summary>
    public static void ShouldConfirmApprovalWithoutAlerts(this IRenderedComponent<ReviewImageAccessibility> cut)
    {
        cut.FindAll("[role='alert']").ShouldBeEmpty();
        cut.Markup.ShouldContain("Accessibility text approved for publication.", StringComparison.Ordinal);
    }
}
