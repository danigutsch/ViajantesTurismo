using Microsoft.AspNetCore.Components;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>Drives the confirmation of a messaging control, on the panel or a page that hosts it.</summary>
internal static class MessagingControlPanelDriver
{
    /// <summary>Types the reason for the control.</summary>
    public static async Task EnterControlReason<TComponent>(this IRenderedComponent<TComponent> panel, string reason)
        where TComponent : IComponent =>
        await panel.Find("#messaging-control-reason").InputAsync(new ChangeEventArgs { Value = reason });

    /// <summary>Confirms the control with whatever was typed.</summary>
    public static async Task ConfirmMessagingControl<TComponent>(this IRenderedComponent<TComponent> panel)
        where TComponent : IComponent =>
        await MessagingControlScenario.FindButton(panel, "Confirm").ClickAsync();
}
