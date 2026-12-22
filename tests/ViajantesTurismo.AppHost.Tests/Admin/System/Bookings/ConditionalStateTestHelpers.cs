using SharedKernel.Testing.Playwright;
using Microsoft.Playwright;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.Helpers;
using static Microsoft.Playwright.Assertions;

namespace ViajantesTurismo.AppHost.Tests.Admin.System.Bookings;

public static class ConditionalStateTestHelpers
{
    /// <summary>Expects the open booking edit page to show a terminal booking: warned, notes editable, discount locked and not deletable.</summary>
    /// <param name="page">The page showing the booking edit form.</param>
    /// <param name="terminalStateText">The text the warning contains.</param>
    /// <param name="statusBadgeText">The text the status badge contains.</param>
    public static async Task ShouldShowTerminalBookingEditState(
        IPage page,
        string terminalStateText,
        string statusBadgeText)
    {
        ArgumentNullException.ThrowIfNull(page);

        await Expect(page.Locator(".alert-warning")).ToContainTextAsync(terminalStateText);
        await Expect(page.Locator(".booking-status-badge")).ToContainTextAsync(statusBadgeText);
        await Expect(page.Locator("#notes")).ToBeEnabledAsync();
        await Expect(page.Locator("#discountType")).ToBeDisabledAsync();
        await Expect(page.GetButton("Update Booking")).ToBeEnabledAsync();
        await Expect(page.GetButton("Delete Booking")).Not.ToBeVisibleAsync();
    }
}
