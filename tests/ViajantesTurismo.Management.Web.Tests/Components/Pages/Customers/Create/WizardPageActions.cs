using Microsoft.AspNetCore.Components;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Create;

/// <summary>Uses the buttons of a customer creation wizard page.</summary>
internal static class WizardPageActions
{
    /// <summary>Clicks the first button whose text contains the label.</summary>
    public static async Task ClickButton<TPage>(this IRenderedComponent<TPage> cut, string label)
        where TPage : IComponent
    {
        var button = cut.FindAll("button").First(candidate => candidate.TextContent.Contains(label, StringComparison.Ordinal));
        await cut.InvokeAsync(() => button.Click());
    }
}
