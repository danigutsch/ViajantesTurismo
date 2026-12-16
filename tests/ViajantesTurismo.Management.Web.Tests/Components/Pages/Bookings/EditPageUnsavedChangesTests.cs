using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Bookings;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

[TestScope(TestScope.Component)]
public sealed class EditPageUnsavedChangesTests : BunitContext
{
    private const string DialogSelector = ".confirm-dialog";

    private readonly FakeBookingsApiClient _bookings = new();

    public EditPageUnsavedChangesTests()
    {
        Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(new RecordingUiFailureReporter());
        Services.AddSingleton(TimeProvider.System);
        Services.AddSingleton<IBookingsApiClient>(_bookings);
        Services.AddSingleton<ICustomersApiClient>(new FakeCustomersApiClient());
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData(BookingStatusDto.Pending, "Confirm Booking")]
    [InlineData(BookingStatusDto.Confirmed, "Complete Booking")]
    public async Task A_status_action_keeps_unsaved_changes_when_staff_choose_to_keep_editing(BookingStatusDto status, string action)
    {
        // Arrange
        var booking = BuildBookingDto(status: status, notes: "Original notes");
        _bookings.AddBooking(booking);
        var cut = Render<Edit>(parameters => parameters.Add(page => page.Id, booking.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("#notes"));
        await cut.Find("#notes").ChangeAsync("Typed but not saved");

        // Act
        await cut.InvokeAsync(() => cut.FindAll("button").First(button => button.TextContent.Contains(action, StringComparison.Ordinal)).Click());
        await cut.WaitForAssertionAsync(() => cut.Find(DialogSelector).TextContent.ShouldContain("changes that are not saved", StringComparison.Ordinal));
        await cut.InvokeAsync(() => cut.FindAll($"{DialogSelector} button").First(button => button.TextContent.Trim() == "Keep editing").Click());

        // Assert
        cut.Find("#notes").GetAttribute("value").ShouldBe("Typed but not saved");
        cut.FindComponent<BookingStatusBadge>().Instance.Status.ShouldBe(status);
    }

    [Fact]
    public async Task A_status_action_runs_after_staff_agree_to_discard_unsaved_changes()
    {
        // Arrange
        var booking = BuildBookingDto(status: BookingStatusDto.Pending, notes: "Original notes");
        _bookings.AddBooking(booking);
        var cut = Render<Edit>(parameters => parameters.Add(page => page.Id, booking.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("#notes"));
        await cut.Find("#notes").ChangeAsync("Typed but not saved");

        // Act
        await cut.InvokeAsync(() => cut.FindAll("button").First(button => button.TextContent.Contains("Confirm Booking", StringComparison.Ordinal)).Click());
        await cut.WaitForAssertionAsync(() => cut.Find(DialogSelector));
        await cut.InvokeAsync(() => cut.FindAll($"{DialogSelector} button").First(button => button.TextContent.Trim() == "Discard changes").Click());

        // Assert
        await cut.WaitForAssertionAsync(() =>
            cut.FindComponent<BookingStatusBadge>().Instance.Status.ShouldBe(BookingStatusDto.Confirmed));
        cut.Find("#notes").GetAttribute("value").ShouldBe("Original notes");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_cancellation_question_mentions_unsaved_changes_only_when_there_are_any(bool edited)
    {
        // Arrange
        var booking = BuildBookingDto(status: BookingStatusDto.Confirmed, notes: "Original notes");
        _bookings.AddBooking(booking);
        var cut = Render<Edit>(parameters => parameters.Add(page => page.Id, booking.Id));
        await cut.WaitForAssertionAsync(() => cut.Find("#notes"));
        await cut.Find("#notes").ChangeAsync(edited ? "Typed but not saved" : "Original notes");

        // Act
        await cut.InvokeAsync(() => cut.FindAll("button").First(button => button.TextContent.Contains("Cancel Booking", StringComparison.Ordinal)).Click());

        // Assert
        await cut.WaitForAssertionAsync(() => cut.Find(DialogSelector));
        cut.Find(DialogSelector).TextContent.Contains("Your unsaved changes will be lost.", StringComparison.Ordinal).ShouldBe(edited);
    }
}
