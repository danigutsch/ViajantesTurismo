using SharedKernel.Testing.Playwright;
using SharedKernel.Testing;
using Microsoft.Playwright;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.Bases;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.Fixtures;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.Helpers;
using ViajantesTurismo.Admin.Testing.Integration.Helpers;
namespace ViajantesTurismo.AppHost.Tests.Admin.System.Bookings;

[TestScope(TestScope.System)]
public class BookingEditStateTests(AspireSystemTestFixture fixture) : AspireSystemTestBase<AspireSystemTestFixture>(fixture)
{
    [Fact]
    public async Task Cancelled_booking_edit_hides_payment_and_action_buttons()
    {
        // Arrange
        var tour = await ApiClient.CreateTour(new CreateTourOptions { MinCustomers = 1, MaxCustomers = 20 });
        var customer = await ApiClient.CreateCustomer();
        var booking = await ApiClient.CreateCancelledBooking(tour.Id, customer.Id);

        // Act
        await BookingWorkflow.NavigateToEdit(booking.Id);

        // Assert
        await BookingEditStateTestHelpers.ExpectWarningContains(Page, "cancelled", "booked services can no longer");
        await Expect(Page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = "Record and allocate receipts" })).ToBeVisibleAsync();
        await BookingEditStateTestHelpers.ExpectPaymentsSummaryVisible(Page);
        await Expect(Page.GetButton("Confirm Booking")).Not.ToBeVisibleAsync();
        await Expect(Page.GetButton("Complete Booking")).Not.ToBeVisibleAsync();
        await Expect(Page.GetButton("Cancel Booking")).Not.ToBeVisibleAsync();
        await Expect(Page.GetButton("Delete Booking")).Not.ToBeVisibleAsync();
    }

    [Fact]
    public async Task Confirmed_booking_edit_shows_status_actions_without_delete_and_payment_section()
    {
        // Arrange
        var tour = await ApiClient.CreateTour(new CreateTourOptions { MinCustomers = 1, MaxCustomers = 20 });
        var customer = await ApiClient.CreateCustomer();
        var booking = await ApiClient.CreateConfirmedBooking(tour.Id, customer.Id);

        // Act
        await BookingWorkflow.NavigateToEdit(booking.Id);

        // Assert
        await Expect(Page.Locator(".alert-warning")).Not.ToBeVisibleAsync();
        await Expect(Page.Locator(".booking-status-badge")).ToContainTextAsync("Confirmed");
        await Expect(Page.Locator("#notes")).ToBeEnabledAsync();
        await Expect(Page.GetButton("Update Booking")).ToBeEnabledAsync();
        await Expect(Page.GetButton("Complete Booking")).ToBeVisibleAsync();
        await Expect(Page.GetButton("Cancel Booking")).ToBeVisibleAsync();
        await Expect(Page.GetButton("Delete Booking")).Not.ToBeVisibleAsync();
        await Expect(Page.GetButton("Confirm Booking")).Not.ToBeVisibleAsync();
        await BookingEditStateTestHelpers.ExpectPaymentsSummaryVisible(Page);
    }
}
