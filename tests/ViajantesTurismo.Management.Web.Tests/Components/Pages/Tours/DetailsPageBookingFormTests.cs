using SharedKernel.Testing;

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
        var page = new TourDetailsScenario(this);
        var tour = BuildTourDto(name: "Form Tour");
        var cut = page.Show(tour);
        await cut.WaitForAssertionAsync(() => cut.Find("button:contains('Add Booking')"));
        await cut.Find("button:contains('Add Booking')").ClickAsync();
        var form = cut.FindComponent<BookingCreateForm>();

        // Act
        await form.Find("form").SubmitAsync();

        // Assert
        cut.FindComponents<BookingCreateForm>().ShouldHaveSingleItem();
        cut.Markup.ShouldNotContain("Booking created successfully.", StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("Failed to create booking", StringComparison.Ordinal);
        var stored = await page.Bookings.GetBookingPage(1, default, false, Xunit.TestContext.Current.CancellationToken);
        stored.Value.ShouldNotBeNull().Items.ShouldBeEmpty();
    }
}
