using SharedKernel.Blazor;
using SharedKernel.HttpClients;
using ViajantesTurismo.Management.Web.Helpers;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Management.Web.Components.Pages.Bookings;

/// <summary>Says why the API did not change a booking, and what to do next. A lost race can be sent again; a refused rule cannot.</summary>
internal static class BookingFailureMessages
{
    /// <summary>Returns the message for a booking that was not created. The form stays open with its values.</summary>
    /// <param name="outcome">The failed outcome.</param>
    public static string ForCreate(HttpOutcome outcome) => ForConflict(
        outcome,
        "Failed to create booking. Please try again.",
        "We couldn't create the booking, because the tour changed at the same time. Nothing was saved. Try again.",
        "We couldn't create the booking, because the tour or a traveler does not allow it. The tour can be full or retired, " +
        "or a traveler's data can have been erased. Check the tour and the travelers before you try again.");

    /// <summary>Returns the message for an edit that was not saved. The page has read the booking again and keeps the typed values.</summary>
    /// <param name="outcome">The failed outcome.</param>
    public static string ForUpdate(HttpOutcome outcome) => ForConflict(
        outcome,
        UserFacingErrorMessage.ForOperation("update the booking"),
        "We couldn't update the booking, because the booking or its tour changed at the same time. Check the current booking and save again.",
        "We couldn't update the booking, because its state does not allow it. The booking can be cancelled or completed, " +
        "its tour can be full or retired, a document hold can protect its travelers, or the companion's data can have been erased. Check the booking and its tour.");

    /// <summary>Returns the message for an action, such as a confirmation, that was not done.</summary>
    /// <param name="outcome">The failed outcome.</param>
    /// <param name="action">The action, such as "confirm the booking".</param>
    public static string ForAction(HttpOutcome outcome, string action) => ForConflict(
        outcome,
        UserFacingErrorMessage.ForOperation(action),
        $"We couldn't {action}, because the booking or its tour changed at the same time. Reload the page and try again.",
        $"We couldn't {action}, because its state does not allow it. The booking can have another status, " +
        "or its tour can be full or retired. Reload the page to see the current booking.");

    private static string ForConflict(HttpOutcome outcome, string otherFailure, string lostRace, string refusedRule) =>
        new HttpOutcomeMessages(otherFailure)
            .With(HttpOutcomeKind.Conflict, outcome.ProblemCode == ApiProblemCodes.ConcurrencyConflict ? lostRace : refusedRule)
            .For(outcome.Kind);
}
