using SharedKernel.Blazor;

namespace ViajantesTurismo.Management.Web.Helpers;

/// <summary>Asks the questions that the pages of the Management portal put to staff.</summary>
internal static class ConfirmDialogExtensions
{
    /// <summary>Asks whether to discard the changes on the page that are not saved.</summary>
    /// <param name="dialog">The dialog of the page.</param>
    /// <returns><see langword="true"/> to discard them and continue, <see langword="false"/> to keep editing.</returns>
    public static async Task<bool> ConfirmDiscard(this ConfirmDialog dialog)
    {
        ArgumentNullException.ThrowIfNull(dialog);

        return await dialog.Ask(new ConfirmDialogRequest
        {
            Message = "This page has changes that are not saved. If you continue, they will be lost.",
            Title = "Unsaved Changes",
            ConfirmText = "Discard changes",
            CancelText = "Keep editing",
            Destructive = true
        });
    }
}
