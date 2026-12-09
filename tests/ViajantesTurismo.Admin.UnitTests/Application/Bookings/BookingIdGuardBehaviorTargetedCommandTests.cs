using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Bookings.CompleteBooking;
using ViajantesTurismo.Admin.Application.Bookings.DeleteBooking;
using ViajantesTurismo.Admin.Application.Bookings.UpdateBookingDetails;
using ViajantesTurismo.Admin.Application.Bookings.UpdateBookingDiscount;
using ViajantesTurismo.Admin.Application.Bookings.UpdateBookingNotes;
using ViajantesTurismo.Admin.Application.Bookings.Pipeline;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.UnitTests.Application.Bookings;

[TestFocus(TestFocus.CoreBehavior)]
public sealed class BookingIdGuardBehaviorTargetedCommandTests
{
    [Fact]
    public async Task Handle_short_circuits_a_complete_command_with_an_empty_booking_ID()
    {
        // Arrange
        var behavior = new BookingIdGuardBehavior<CompleteBookingCommand, Result>();
        var called = false;

        // Act
        var result = await behavior.Handle(
            new CompleteBookingCommand(Guid.Empty),
            () =>
            {
                called = true;
                return ValueTask.FromResult(Result.Ok());
            },
            TestContext.Current.CancellationToken);

        // Assert
        called.ShouldBeFalse();
        result.ShouldBe(BookingErrors.BookingNotFound());
    }

    [Fact]
    public async Task Handle_short_circuits_a_delete_command_with_an_empty_booking_ID()
    {
        // Arrange
        var behavior = new BookingIdGuardBehavior<DeleteBookingCommand, Result>();
        var called = false;

        // Act
        var result = await behavior.Handle(
            new DeleteBookingCommand(Guid.Empty),
            () =>
            {
                called = true;
                return ValueTask.FromResult(Result.Ok());
            },
            TestContext.Current.CancellationToken);

        // Assert
        called.ShouldBeFalse();
        result.ShouldBe(BookingErrors.BookingNotFound());
    }

    [Fact]
    public async Task Handle_short_circuits_an_update_details_command_with_an_empty_booking_ID()
    {
        // Arrange
        var behavior = new BookingIdGuardBehavior<UpdateBookingDetailsCommand, Result>();
        var called = false;

        // Act
        var result = await behavior.Handle(
            new UpdateBookingDetailsCommand(Guid.Empty, RoomTypeDto.DoubleOccupancy, BikeTypeDto.Regular, null, null),
            () =>
            {
                called = true;
                return ValueTask.FromResult(Result.Ok());
            },
            TestContext.Current.CancellationToken);

        // Assert
        called.ShouldBeFalse();
        result.ShouldBe(BookingErrors.BookingNotFound());
    }

    [Fact]
    public async Task Handle_short_circuits_an_update_discount_command_with_an_empty_booking_ID()
    {
        // Arrange
        var behavior = new BookingIdGuardBehavior<UpdateBookingDiscountCommand, Result>();
        var called = false;

        // Act
        var result = await behavior.Handle(
            new UpdateBookingDiscountCommand(Guid.Empty, DiscountTypeDto.None, 0m, null),
            () =>
            {
                called = true;
                return ValueTask.FromResult(Result.Ok());
            },
            TestContext.Current.CancellationToken);

        // Assert
        called.ShouldBeFalse();
        result.ShouldBe(BookingErrors.BookingNotFound());
    }

    [Fact]
    public async Task Handle_short_circuits_an_update_notes_command_with_an_empty_booking_ID()
    {
        // Arrange
        var behavior = new BookingIdGuardBehavior<UpdateBookingNotesCommand, Result>();
        var called = false;

        // Act
        var result = await behavior.Handle(
            new UpdateBookingNotesCommand(Guid.Empty, null),
            () =>
            {
                called = true;
                return ValueTask.FromResult(Result.Ok());
            },
            TestContext.Current.CancellationToken);

        // Assert
        called.ShouldBeFalse();
        result.ShouldBe(BookingErrors.BookingNotFound());
    }
}
