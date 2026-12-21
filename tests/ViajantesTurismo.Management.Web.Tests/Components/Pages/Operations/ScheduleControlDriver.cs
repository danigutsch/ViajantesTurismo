using Microsoft.AspNetCore.Components;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>Drives the schedule controls shown by the maintenance panel and timeline.</summary>
internal static class ScheduleControlDriver
{
    /// <summary>Clicks the one button with the given text.</summary>
    public static async Task Click<TComponent>(this IRenderedComponent<TComponent> component, string text)
        where TComponent : IComponent =>
        await component.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == text).ClickAsync();

    /// <summary>Types the reason for the chosen control.</summary>
    public static async Task EnterReason<TComponent>(this IRenderedComponent<TComponent> component, string reason)
        where TComponent : IComponent =>
        await component.Find("#maintenance-control-reason").InputAsync(new ChangeEventArgs { Value = reason });

    /// <summary>Clicks the one button with the given text inside the open confirmation.</summary>
    public static async Task ClickInConfirmation<TComponent>(this IRenderedComponent<TComponent> component, string text)
        where TComponent : IComponent =>
        await component.FindAll("fieldset button").ShouldHaveSingleItem(button => button.TextContent.Trim() == text).ClickAsync();

    /// <summary>Confirms the chosen control with whatever was typed.</summary>
    public static async Task ConfirmControl<TComponent>(this IRenderedComponent<TComponent> component)
        where TComponent : IComponent =>
        await component.ClickInConfirmation("Confirm control");
}
