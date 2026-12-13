using SharedKernel.Testing;
using Details = ViajantesTurismo.Management.Web.Components.Pages.Tours.Details;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Tours;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class DetailsPageBookingFormTests : BunitContext
{
    [Fact]
    public async Task A_booking_form_without_a_customer_stays_open_and_creates_nothing()
    {
        // Arrange
        JSInterop.Mode = JSRuntimeMode.Loose;
        var tours = new FakeToursApiClient();
        var bookings = new FakeBookingsApiClient();
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<IToursApiClient>(tours);
        Services.AddSingleton<IBookingsApiClient>(bookings);
        Services.AddSingleton<ICustomersApiClient>(new FakeCustomersApiClient());
        Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(new RecordingUiFailureReporter());
        var tour = BuildTourDto(name: "Form Tour");
        tours.AddTour(tour);
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, tour.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("button:contains('Add Booking')"));
        await cut.Find("button:contains('Add Booking')").ClickAsync();
        var form = cut.FindComponent<BookingCreateForm>();

        // Act
        await form.Find("form").SubmitAsync();

        // Assert
        cut.FindComponents<BookingCreateForm>().ShouldHaveSingleItem();
        cut.Markup.ShouldNotContain("Booking created successfully.", StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("Failed to create booking", StringComparison.Ordinal);
        var page = await bookings.GetBookingPage(1, default, false, Xunit.TestContext.Current.CancellationToken);
        page.Value.ShouldNotBeNull().Items.ShouldBeEmpty();
    }
}
