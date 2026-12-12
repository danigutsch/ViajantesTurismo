using SharedKernel.Testing;
using Microsoft.Playwright;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.Bases;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.Fixtures;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.Helpers;
using ViajantesTurismo.Admin.Testing.Integration.Helpers;
using SharedKernel.Testing.Playwright;
using System.Text.RegularExpressions;

namespace ViajantesTurismo.AppHost.Tests.Admin.System.Bookings;

[TestScope(TestScope.System)]
public class BookingDeleteAndDialogTests(AspireSystemTestFixture fixture) : AspireSystemTestBase<AspireSystemTestFixture>(fixture)
{
    [Fact]
    public async Task Can_delete_booking_via_confirm_dialog()
    {
        // Arrange
        var api = ApiClient;
        var tour = await api.CreateTour();
        var customer = await api.CreateCustomer();
        var booking = await api.CreateBooking(tour.Id, customer.Id);

        // Act
        await BookingWorkflow.NavigateToEdit(booking.Id);
        var deleteButton = Page.GetButton("Delete Booking");
        await deleteButton.ClickAsync();

        // Assert
        await Page.ShouldHaveTitle("Edit Booking");
        await Expect(deleteButton).ToBeVisibleAsync();
        var dialog = Page.Locator(".modal.show");
        await Expect(dialog).ToBeVisibleAsync();
        await Expect(dialog.Locator(".modal-title")).ToContainTextAsync("Delete Booking");
        await Expect(dialog.GetByText("cannot be undone")).ToBeVisibleAsync();

        // Act
        await dialog.GetButton("No").ClickAsync();

        // Assert
        await Expect(dialog).Not.ToBeVisibleAsync();
        await Expect(Page.GetButton("Delete Booking")).ToBeVisibleAsync();

        // Act
        await deleteButton.ClickAsync();
        var dialog2 = Page.Locator(".modal.show");
        await Expect(dialog2).ToBeVisibleAsync();
        await dialog2.GetButton("Yes, Delete").ClickAsync();

        // Assert
        await Expect(Page).ToHaveURLAsync(new Regex("/bookings$"));
        await Page.ShouldHaveTitle("Bookings");
        await NavigateTo($"/bookings/{booking.Id}");
        var missingBookingAlert = Page.Locator("[role='alert']", new PageLocatorOptions { HasText = "Booking not found." });
        await Expect(missingBookingAlert).ToHaveCountAsync(1);
        await Expect(missingBookingAlert).ToBeVisibleAsync();
    }
}
