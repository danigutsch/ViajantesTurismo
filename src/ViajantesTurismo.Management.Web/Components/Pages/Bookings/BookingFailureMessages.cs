using SharedKernel.Blazor;
using SharedKernel.HttpClients;
using ViajantesTurismo.Management.Web.Helpers;

namespace ViajantesTurismo.Management.Web.Components.Pages.Bookings;

/// <summary>Says why the API did not change a booking, and what to do next.</summary>
internal static class BookingFailureMessages
{
    /// <summary>Returns the message for a booking that was not created. The form stays open with its values.</summary>
    /// <param name="kind">The kind of the failed outcome.</param>
    public static string ForCreate(HttpOutcomeKind kind) =>
        new HttpOutcomeMessages("Failed to create booking. Please try again.")
            .With(HttpOutcomeKind.Conflict, "We couldn't create the booking, because the tour changed or does not allow it. Check the tour and try again.")
            .For(kind);

    /// <summary>Returns the message for an edit that was not saved. The page has read the booking again and keeps the typed values.</summary>
    /// <param name="kind">The kind of the failed outcome.</param>
    public static string ForUpdate(HttpOutcomeKind kind) => ForChange(kind, "update the booking", "Check the booking and try again.");

    /// <summary>Returns the message for an action, such as a confirmation, that was not done.</summary>
    /// <param name="kind">The kind of the failed outcome.</param>
    /// <param name="action">The action, such as "confirm the booking".</param>
    public static string ForAction(HttpOutcomeKind kind, string action) => ForChange(kind, action, "Reload the page and try again.");

    private static string ForChange(HttpOutcomeKind kind, string action, string nextStep) =>
        new HttpOutcomeMessages(UserFacingErrorMessage.ForOperation(action))
            .With(HttpOutcomeKind.Conflict, $"We couldn't {action}, because the booking or its tour changed or does not allow it. {nextStep}")
            .For(kind);
}
