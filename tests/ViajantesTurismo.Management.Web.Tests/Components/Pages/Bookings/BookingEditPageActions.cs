using Microsoft.AspNetCore.Components;
using ViajantesTurismo.Management.Web.Components.Pages.Bookings;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

/// <summary>What an operator does on the booking edit page.</summary>
internal static class BookingEditPageActions
{
    /// <summary>Changes the value of the control.</summary>
    public static async Task Choose(this IRenderedComponent<Edit> cut, string selector, string value) =>
        await cut.Find(selector).ChangeAsync(new ChangeEventArgs { Value = value });

    /// <summary>Clicks the first button whose text contains the given text.</summary>
    public static async Task ClickButton(this IRenderedComponent<Edit> cut, string text)
    {
        var button = cut.FindAll("button").First(candidate => candidate.TextContent.Contains(text, StringComparison.Ordinal));
        await cut.InvokeAsync(() => button.Click());
    }

    /// <summary>Presses the named button of the open unsaved-changes dialog.</summary>
    public static async Task ChooseInUnsavedChangesDialog(this IRenderedComponent<Edit> cut, string text) =>
        await cut.InvokeAsync(() => cut.FindAll(".confirm-dialog button").First(button => button.TextContent.Trim() == text).Click());

    /// <summary>Answers "No" to the open confirmation dialog.</summary>
    public static async Task DeclineDialog(this IRenderedComponent<Edit> cut)
    {
        var noButton = cut.FindAll("button").First(button => button.TextContent.Trim() == "No");
        await cut.InvokeAsync(() => noButton.Click());
    }

    /// <summary>Waits until a save announces the redirect.</summary>
    public static async Task WaitForRedirectNotice(this IRenderedComponent<Edit> cut) =>
        await cut.WaitForAssertionAsync(() => cut.FindAll(".alert.alert-info")
            .ShouldContain(alert => alert.TextContent.Contains("Redirecting", StringComparison.Ordinal)));

    /// <summary>Cancels the announced redirect and lets the save finish.</summary>
    public static async Task CancelRedirect(this IRenderedComponent<Edit> cut, Task saving)
    {
        var redirectAlert = cut.FindAll(".alert.alert-info")
            .ShouldHaveSingleItem(alert => alert.TextContent.Contains("Redirecting", StringComparison.Ordinal));
        var cancelButton = redirectAlert.QuerySelector("button").ShouldNotBeNull();
        await cut.InvokeAsync(() => cancelButton.Click());
        await saving;
    }
}
