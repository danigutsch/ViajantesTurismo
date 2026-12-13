using SharedKernel.Blazor;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Bookings;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class BookingDetailsContentTests : BunitContext
{
    private readonly FakeBookingsApiClient bookingsApi = new();

    public BookingDetailsContentTests()
    {
        Services.AddSingleton<IUiFailureReporter>(new RecordingUiFailureReporter());
        Services.AddSingleton(TimeProvider.System);
        var authorization = AddAuthorization();
        authorization.SetAuthorized("admin@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Admin");
        Services.AddSingleton<IBookingsApiClient>(bookingsApi);
        Services.AddSingleton<IDocumentsApiClient>(new FakeDocumentsApiClient());
    }

    [Fact]
    public void A_missing_booking_is_reported_as_not_found()
    {
        // Arrange
        var bookingId = Guid.NewGuid();

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, bookingId));
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Booking not found.", StringComparison.Ordinal));

        // Assert
        cut.Markup.ShouldNotContain("We couldn't load the booking right now.", StringComparison.Ordinal);
        cut.FindAll("a").Count(link => link.TextContent.Contains("Edit Booking", StringComparison.Ordinal)).ShouldBe(0);
    }

    [Theory]
    [InlineData("Loyal customer", "Vegetarian meals", true)]
    [InlineData(null, null, false)]
    public void Optional_booking_text_is_shown_only_when_recorded(string? discountReason, string? notes, bool shown)
    {
        // Arrange
        var companion = shown ? Guid.NewGuid() : (Guid?)null;
        var booking = BuildBookingDto(
            discountType: DiscountTypeDto.Percentage, discountAmount: 10, discountReason: discountReason, notes: notes,
            companionId: companion, companionName: shown ? "Companion Rider" : null);
        bookingsApi.AddBooking(booking);

        // Act
        var cut = Render<Details>(parameters => parameters.Add(page => page.Id, booking.Id));
        cut.WaitForAssertion(() => cut.Find("h1"));

        // Assert
        cut.Markup.Contains("Reason: Loyal customer", StringComparison.Ordinal).ShouldBe(shown);
        cut.FindAll("p.text-pre-wrap").Select(paragraph => paragraph.TextContent).ToArray().ShouldBe(shown ? ["Vegetarian meals"] : []);
    }
}
