using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Bookings;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class BookingHistoryFailureTests : BunitContext
{
    private readonly RecordingUiFailureReporter failures = new();

    public BookingHistoryFailureTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(failures);
        Services.AddSingleton<IBookingsApiClient>(new FailingBookingHistoryApiClient(
            new FakeBookingsApiClient(), new InvalidOperationException("history replica host leaked")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_history_read_that_throws_is_reported_without_its_details(bool byTour)
    {
        // Arrange
        var owner = Guid.NewGuid();

        // Act
        var cut = Render<BookingHistory>(parameters => parameters
            .Add(page => page.OwnerId, owner)
            .Add(page => page.IsTourHistory, byTour));
        cut.WaitForAssertion(() => cut.Find("[role='alert']"));

        // Assert
        var alert = cut.Find("[role='alert']");
        alert.TextContent.ShouldBe("We couldn't load bookings right now. Please try again.");
        cut.Markup.ShouldNotContain("history replica host leaked", StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("Loading bookings", StringComparison.Ordinal);
        failures.Reports.ShouldBe([(nameof(InvalidOperationException), "bookings.history.load")]);
    }
}
