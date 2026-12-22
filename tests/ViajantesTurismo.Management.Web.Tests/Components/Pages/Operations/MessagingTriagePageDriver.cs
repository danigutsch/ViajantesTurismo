namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>Drives the table row actions of the messaging triage pages.</summary>
internal static class MessagingTriagePageDriver
{
    /// <summary>Clicks the one row action whose text is <paramref name="action"/>.</summary>
    public static async Task ClickRowAction<TComponent>(this IRenderedComponent<TComponent> page, string action)
        where TComponent : Microsoft.AspNetCore.Components.IComponent =>
        await page.FindAll("tbody tr button").ShouldHaveSingleItem(button => button.TextContent.Trim() == action).ClickAsync();
}
