using ViajantesTurismo.Management.Web.Components.Pages.Bookings;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

/// <summary>Expectations about the booking edit page and what it reports.</summary>
internal static class BookingEditPageShouldExtensions
{
    /// <summary>The booked services are locked while the notes and the submit button stay usable.</summary>
    public static void ShouldLockBookedServicesOnly(this IRenderedComponent<Edit> cut)
    {
        cut.Find("#roomType").HasAttribute("disabled").ShouldBeTrue();
        cut.Find("#principalBikeType").HasAttribute("disabled").ShouldBeTrue();
        cut.Find("#discountType").HasAttribute("disabled").ShouldBeTrue();
        cut.Find("#notes").HasAttribute("disabled").ShouldBeFalse();
        cut.Find("button[type='submit']").HasAttribute("disabled").ShouldBeFalse();
    }

    /// <summary>The toast shows the message.</summary>
    public static async Task ShouldShowToast(this IRenderedComponent<Edit> cut, string message) =>
        await cut.WaitForAssertionAsync(() => cut.Find(".toast__body").TextContent.ShouldContain(message, StringComparison.Ordinal));

    /// <summary>One unexpected failure was reported for each operation, in order.</summary>
    public static void ShouldHaveReportedInvalidOperations(this RecordingUiFailureReporter failures, params string[] operations) =>
        failures.Reports.ShouldBe([.. operations.Select(operation => (nameof(InvalidOperationException), operation))]);
}
