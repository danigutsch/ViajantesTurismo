using SharedKernel.Testing;
using Microsoft.AspNetCore.Components.Web;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class EditPageSaveFailureTests : BunitContext
{
    private const string UpdateFailedMessage = "We couldn't update the booking right now. Please try again.";

    private readonly BookingEditPageScenario _page;

    public EditPageSaveFailureTests() => _page = new BookingEditPageScenario(this);

    [Fact]
    public async Task Unknown_booking_shows_the_not_found_message_with_a_way_back()
    {
        // Arrange
        var unknownId = Guid.NewGuid();

        // Act
        var cut = _page.Render(unknownId);
        await cut.WaitForAssertionAsync(() => cut.Find(".alert.alert-danger"));

        // Assert
        cut.Find(".alert.alert-danger").TextContent.Trim().ShouldBe("Booking not found.");
        cut.Find("a[href='/bookings']").TextContent.Trim().ShouldBe("Back to Bookings");
        cut.FindAll("form").ShouldBeEmpty();
        _page.Failures.Reports.ShouldBeEmpty();
    }

    [Fact]
    public async Task Rejected_details_update_shows_fixed_copy_skips_later_updates_and_reloads_the_booking()
    {
        // Arrange
        var booking = _page.Stored(BuildBookingDto(notes: "Original notes", principalBikeType: BikeTypeDto.Regular));
        _page.Bookings.SetUpdateBookingDetailsOutcome(FakeApiClientOutcomes.TransportFailure());
        var cut = await _page.Open(booking);
        await cut.Choose("#principalBikeType", nameof(BikeTypeDto.EBike));
        await cut.Choose("#notes", "Attempted notes");

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Find(".alert.alert-danger").TextContent.Trim().ShouldBe(UpdateFailedMessage);
        cut.Markup.ShouldNotContain("HTTP transport failed.", StringComparison.Ordinal);
        _page.Bookings.UpdateBookingDetailsCallCount.ShouldBe(1);
        _page.Bookings.UpdateBookingDiscountCallCount.ShouldBe(0);
        _page.Bookings.UpdateBookingNotesCallCount.ShouldBe(0);
        _page.Bookings.GetBookingByIdCallCount.ShouldBe(2);
        cut.Find("#notes").GetAttribute("value").ShouldBe("Attempted notes");
        cut.Find("button[type='submit']").HasAttribute("disabled").ShouldBeFalse();
        _page.Failures.Reports.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(ApiProblemCodes.ConcurrencyConflict, "We couldn't update the booking, because the booking or its tour changed at the same time. Check the current booking and save again.")]
    [InlineData("conflict", "We couldn't update the booking, because its state does not allow it. The booking can be cancelled or completed, its tour can be full or retired, a document hold can protect its travelers, or the companion's data can have been erased. Check the booking and its tour.")]
    public async Task A_conflict_of_an_update_says_whether_to_save_again_or_to_check_the_booking_and_keeps_the_typed_values(string code, string expected)
    {
        // Arrange
        var booking = _page.Stored(BuildBookingDto(notes: "Original notes"));
        _page.Bookings.SetUpdateBookingNotesOutcome(ConflictOutcomes.Create(code));
        var cut = await _page.Open(booking);
        await cut.Choose("#notes", "Attempted notes");

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Find(".alert.alert-danger").TextContent.Trim().ShouldBe(expected);
        cut.Find("#notes").GetAttribute("value").ShouldBe("Attempted notes");
        cut.Find("button[type='submit']").HasAttribute("disabled").ShouldBeFalse();
        _page.Failures.Reports.ShouldBeEmpty();
    }

    [Fact]
    public async Task Changed_discount_is_updated_and_the_new_discount_survives_the_refresh()
    {
        // Arrange
        var booking = _page.Stored(BuildBookingDto(discountType: DiscountTypeDto.None, discountReason: null));
        var cut = await _page.Open(booking, "#discountType");
        await cut.Choose("#discountType", nameof(DiscountTypeDto.Percentage));
        await cut.Choose("#discountAmount", "10");
        await cut.Choose("#discountReason", "Early bird discount offer");

        // Act
        var submitTask = cut.Find("form").SubmitAsync();
        await cut.WaitForAssertionAsync(() => cut.FindAll(".alert.alert-info").ShouldHaveSingleItem().TextContent.ShouldContain("Redirecting", StringComparison.Ordinal));

        // Assert
        _page.Bookings.UpdateBookingDiscountCallCount.ShouldBe(1);
        _page.Bookings.UpdateBookingDetailsCallCount.ShouldBe(0);
        _page.Bookings.UpdateBookingNotesCallCount.ShouldBe(0);
        cut.Find("#discountType").GetAttribute("value").ShouldBe(nameof(DiscountTypeDto.Percentage));
        cut.Find("#discountReason").GetAttribute("value").ShouldBe("Early bird discount offer");
        await cut.CancelRedirect(submitTask);
    }

    [Fact]
    public async Task Rejected_discount_update_shows_fixed_copy_skips_the_notes_update_and_reloads_the_booking()
    {
        // Arrange
        var booking = _page.Stored(BuildBookingDto(notes: "Original notes", discountType: DiscountTypeDto.None, discountReason: null));
        _page.Bookings.SetUpdateBookingDiscountOutcome(FakeApiClientOutcomes.TransportFailure());
        var cut = await _page.Open(booking, "#discountType");
        await cut.Choose("#discountType", nameof(DiscountTypeDto.Percentage));
        await cut.Choose("#discountAmount", "10");
        await cut.Choose("#discountReason", "Early bird discount offer");
        await cut.Choose("#notes", "Attempted notes");

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Find(".alert.alert-danger").TextContent.Trim().ShouldBe(UpdateFailedMessage);
        cut.Markup.ShouldNotContain("HTTP transport failed.", StringComparison.Ordinal);
        _page.Bookings.UpdateBookingDiscountCallCount.ShouldBe(1);
        _page.Bookings.UpdateBookingNotesCallCount.ShouldBe(0);
        _page.Bookings.GetBookingByIdCallCount.ShouldBe(2);
        cut.Find("#notes").GetAttribute("value").ShouldBe("Attempted notes");
        _page.Failures.Reports.ShouldBeEmpty();
    }

    [Fact]
    public async Task Go_to_bookings_after_cancelling_the_redirect_navigates_to_the_bookings_list()
    {
        // Arrange
        var booking = _page.Stored(BuildBookingDto());
        var cut = await _page.Open(booking);
        var submitTask = cut.Find("form").SubmitAsync();
        await cut.WaitForAssertionAsync(() => cut.Find(".alert.alert-info button"));
        await cut.CancelRedirect(submitTask);

        // Act
        await cut.Find(".alert.alert-success button").ClickAsync();

        // Assert
        this.GetNavigationManager().Uri.ShouldEndWith("/bookings", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Submitting_again_while_a_save_is_in_flight_does_not_send_a_second_update()
    {
        // Arrange
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var booking = _page.Stored(BuildBookingDto(notes: "Original notes"));
        _page.Bookings.SetUpdateBookingNotesGate(gate.Task);
        var cut = await _page.Open(booking);
        await cut.Choose("#notes", "Updated notes");
        var firstSubmit = cut.Find("form").SubmitAsync();
        await cut.WaitForAssertionAsync(() => _page.Bookings.UpdateBookingNotesCallCount.ShouldBe(1));

        // Act
        await cut.Find("form").SubmitAsync();
        gate.SetResult();
        await cut.WaitForAssertionAsync(() => cut.Find(".alert.alert-info button"));
        await cut.CancelRedirect(firstSubmit);

        // Assert
        _page.Bookings.UpdateBookingNotesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Removing_the_companion_removes_the_companion_bike_choice()
    {
        // Arrange
        var (_, _, booking) = _page.StoredWithCompanion();
        var cut = await _page.Open(booking, "#companionBikeType");

        // Act
        await cut.Choose("#companionId", string.Empty);

        // Assert
        cut.FindAll("#companionBikeType").ShouldBeEmpty();
    }

    [Fact]
    public async Task Changed_companion_is_shown_by_name_even_when_the_refresh_after_saving_fails()
    {
        // Arrange
        var principal = BuildCustomerDto(firstName: "Alice", lastName: "Principal");
        var companion = BuildCustomerDto(firstName: "Bob", lastName: "Companion", bikeType: BikeTypeDto.Regular);
        _page.Customers.AddCustomer(principal);
        _page.Customers.AddCustomer(companion);
        var booking = _page.Stored(BuildBookingDto(customerId: principal.Id, roomType: RoomTypeDto.DoubleOccupancy, principalBikeType: BikeTypeDto.Regular));
        _page.Bookings.SetGetBookingByIdOutcomeOnCall(2, FakeApiClientOutcomes.TransportFailure<GetBookingDto>());
        var cut = await _page.Open(booking, "#companionId");
        await cut.Choose("#companionId", companion.Id.ToString());

        // Act
        var submitTask = cut.Find("form").SubmitAsync();
        await cut.WaitForAssertionAsync(() => cut.Find(".alert.alert-info button"));

        // Assert
        cut.Markup.ShouldContain("The change was saved, but we couldn't refresh the booking", StringComparison.Ordinal);
        cut.Markup.ShouldContain("Bob Companion", StringComparison.Ordinal);
        _page.Bookings.LastUpdatedDetails.ShouldNotBeNull().CompanionCustomerId.ShouldBe(companion.Id);
        await cut.CancelRedirect(submitTask);
    }

    [Fact]
    public async Task Confirming_a_status_action_while_a_save_is_in_flight_does_not_run_the_action()
    {
        // Arrange
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var booking = _page.Stored(BuildBookingDto(status: BookingStatusDto.Confirmed, notes: "Original notes"));
        _page.Bookings.SetUpdateBookingNotesGate(gate.Task);
        var cut = await _page.Open(booking, ".card.border-danger");
        var cancelButton = cut.FindAll(".card.border-danger button")
            .ShouldHaveSingleItem(button => button.TextContent.Contains("Cancel Booking", StringComparison.Ordinal));
        var cancelClick = Task.Run(async () => await cancelButton.ClickAsync(new MouseEventArgs()), Xunit.TestContext.Current.CancellationToken);
        await cut.WaitForAssertionAsync(() => cut.Find(".confirm-dialog"));
        await cut.Choose("#notes", "Updated notes");
        var submit = cut.Find("form").SubmitAsync();
        await cut.WaitForAssertionAsync(() => _page.Bookings.UpdateBookingNotesCallCount.ShouldBe(1));

        // Act
        var confirmButton = cut.FindAll(".confirm-dialog button")
            .ShouldHaveSingleItem(button => button.TextContent.Contains("Yes, Cancel", StringComparison.Ordinal));
        await confirmButton.ClickAsync(new MouseEventArgs());
        await cancelClick;
        gate.SetResult();
        await cut.WaitForAssertionAsync(() => cut.Find(".alert.alert-info button"));
        await cut.CancelRedirect(submit);

        // Assert
        _page.Bookings.BookingActionCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Switching_from_single_to_double_room_offers_the_companion_choice()
    {
        // Arrange
        var booking = _page.Stored(BuildBookingDto(roomType: RoomTypeDto.SingleOccupancy));
        var cut = await _page.Open(booking, "#roomType");
        cut.FindAll("#companionId").ShouldBeEmpty();

        // Act
        await cut.Choose("#roomType", nameof(RoomTypeDto.DoubleOccupancy));

        // Assert
        cut.Find("label[for='companionId']").TextContent.Trim().ShouldBe("Companion (Optional)");
    }
}
