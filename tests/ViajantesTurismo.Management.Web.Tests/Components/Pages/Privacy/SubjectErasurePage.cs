using ViajantesTurismo.Management.Web.Components.Pages.Privacy;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Privacy;

/// <summary>Drives the erasure actions of the subject request page.</summary>
internal static class SubjectErasurePage
{
    /// <summary>Chooses an erasure action and confirms it in the dialog.</summary>
    /// <param name="page">The rendered page.</param>
    /// <param name="action">The text of the action button.</param>
    /// <returns>A task that completes once the action was handled.</returns>
    public static async Task ChooseAndConfirm(IRenderedComponent<SubjectRequests> page, string action)
    {
        var handled = page.Find($"section[aria-label='Requests'] button:contains('{action}')").ClickAsync();
        await page.WaitForElementAsync("[role='dialog']");
        await page.Find("[role='dialog'] .confirm-dialog__confirm--danger").ClickAsync();
        await handled;
    }
}
