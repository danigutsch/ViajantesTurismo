using ViajantesTurismo.Admin.Application.Bookings.ConfirmBooking;
using ViajantesTurismo.Admin.Application.Bookings.DeleteBooking;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Bookings.ConfirmBooking;

public sealed class ConfirmBookingRejectionTests
{
    [Fact]
    public async Task Confirming_a_cancelled_booking_returns_the_domain_rejection_without_persisting()
    {
        // Arrange
        var scenario = StoredTourScenario.WithCancelledBooking();
        var handler = new ConfirmBookingCommandHandler(scenario.Tours, scenario.UnitOfWork);

        // Act
        var result = await handler.Handle(new ConfirmBookingCommand(scenario.Booking.Id), TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(BookingErrors.InvalidStatusTransition(BookingStatus.Cancelled, BookingStatus.Confirmed));
        scenario.Booking.Status.ShouldBe(BookingStatus.Cancelled);
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Deleting_a_confirmed_booking_returns_the_domain_rejection_and_keeps_the_booking()
    {
        // Arrange
        var scenario = StoredTourScenario.WithConfirmedBooking();
        var handler = new DeleteBookingCommandHandler(scenario.Tours, scenario.UnitOfWork);

        // Act
        var result = await handler.Handle(new DeleteBookingCommand(scenario.Booking.Id), TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(TourErrors.CannotRemoveNonPendingBooking(BookingStatus.Confirmed));
        scenario.Tour.Bookings.ShouldHaveSingleItem().ShouldBeSameAs(scenario.Booking);
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}
