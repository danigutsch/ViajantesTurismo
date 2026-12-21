using ReviewImageAccessibility = ViajantesTurismo.Management.Web.Components.Pages.Catalog.ReviewImageAccessibility;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Uses the accessibility review page as an editor does.</summary>
internal static class ReviewImageAccessibilityPageDriver
{
    /// <summary>Renders the review page of a new tour.</summary>
    public static IRenderedComponent<ReviewImageAccessibility> OpenAccessibilityReview(this BunitContext context) =>
        context.Render<ReviewImageAccessibility>(parameters => parameters.Add(component => component.Id, Guid.CreateVersion7()));

    /// <summary>Renders the review page and waits until a pending photo can be approved.</summary>
    public static IRenderedComponent<ReviewImageAccessibility> OpenReviewOfPendingPhoto(this BunitContext context)
    {
        var cut = context.OpenAccessibilityReview();
        cut.WaitForState(() => cut.FindAll("button.btn-primary").Count == 1);
        return cut;
    }
}
