using ViajantesTurismo.Management.Web.Components.Pages.Privacy;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Privacy;

/// <summary>Clicks the actions of the subject request page.</summary>
internal static class SubjectRequestsPageDriver
{
    /// <summary>Clicks the one button with the given text.</summary>
    public static async Task Click(this IRenderedComponent<SubjectRequests> page, string text) =>
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == text).ClickAsync();
}
