using SharedKernel.Testing;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

[TestScope(TestScope.Component)]
public sealed class EditPageUnsavedChangesTests : BunitContext
{
    private const string DialogSelector = ".confirm-dialog";

    private readonly BookingEditPageScenario _page;

    public EditPageUnsavedChangesTests()
    {
        _page = new BookingEditPageScenario(this);
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData(BookingStatusDto.Pending, "Confirm Booking")]
    [InlineData(BookingStatusDto.Confirmed, "Complete Booking")]
    public async Task A_status_action_keeps_unsaved_changes_when_staff_choose_to_keep_editing(BookingStatusDto status, string action)
    {
        // Arrange
        var booking = _page.Stored(BuildBookingDto(status: status, notes: "Original notes"));
        var cut = await _page.Open(booking, "#notes");
        await cut.Find("#notes").ChangeAsync("Typed but not saved");

        // Act
        await cut.ClickButton(action);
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
        var booking = _page.Stored(BuildBookingDto(status: BookingStatusDto.Pending, notes: "Original notes"));
        var cut = await _page.Open(booking, "#notes");
        await cut.Find("#notes").ChangeAsync("Typed but not saved");

        // Act
        await cut.ClickButton("Confirm Booking");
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
        var booking = _page.Stored(BuildBookingDto(status: BookingStatusDto.Confirmed, notes: "Original notes"));
        var cut = await _page.Open(booking, "#notes");
        await cut.Find("#notes").ChangeAsync(edited ? "Typed but not saved" : "Original notes");

        // Act
        await cut.ClickButton("Cancel Booking");

        // Assert
        await cut.WaitForAssertionAsync(() => cut.Find(DialogSelector));
        cut.Find(DialogSelector).TextContent.Contains("Your unsaved changes will be lost.", StringComparison.Ordinal).ShouldBe(edited);
    }
}
