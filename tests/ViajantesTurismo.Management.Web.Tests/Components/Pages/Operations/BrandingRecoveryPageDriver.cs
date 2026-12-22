using Microsoft.AspNetCore.Components;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>Drives the forms of the Branding recovery page.</summary>
internal static class BrandingRecoveryPageDriver
{
    /// <summary>Clicks the one button with the given text.</summary>
    public static async Task Click(this IRenderedComponent<BrandingRecovery> page, string text) =>
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == text).ClickAsync();

    /// <summary>Types the reason for beginning a recovery.</summary>
    public static async Task EnterBeginReason(this IRenderedComponent<BrandingRecovery> page, string reason) =>
        await page.Find("#branding-recovery-begin-reason").InputAsync(new ChangeEventArgs { Value = reason });

    /// <summary>Confirms beginning a recovery with whatever was typed.</summary>
    public static async Task ConfirmBegin(this IRenderedComponent<BrandingRecovery> page) => await page.Click("Confirm begin recovery");

    /// <summary>Types the identity, incident reference and reason of a reseed, without confirming it.</summary>
    public static async Task FillReseed(
        this IRenderedComponent<BrandingRecovery> page, string eventId, string epoch, string revision, string incident, string reason)
    {
        await page.Find("#branding-reseed-event").InputAsync(new ChangeEventArgs { Value = eventId });
        await page.Find("#branding-reseed-epoch").InputAsync(new ChangeEventArgs { Value = epoch });
        await page.Find("#branding-reseed-revision").InputAsync(new ChangeEventArgs { Value = revision });
        await page.Find("#branding-reseed-incident").InputAsync(new ChangeEventArgs { Value = incident });
        await page.Find("#branding-reseed-reason").InputAsync(new ChangeEventArgs { Value = reason });
    }

    /// <summary>Confirms the reseed authorization with whatever was typed.</summary>
    public static async Task ConfirmReseed(this IRenderedComponent<BrandingRecovery> page) => await page.Click("Confirm reseed authorization");
}
