using ViajantesTurismo.Admin.Application.Bookings.ConfirmBooking;
using ViajantesTurismo.Admin.Application.Bookings.DeleteBooking;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Bookings.ConfirmBooking;

public sealed class ConfirmBookingRejectionTests
{
    [Fact]
    public async Task Confirming_a_cancelled_booking_returns_the_domain_rejection_without_persisting()
    {
        // Arrange
        var tourStore = new FakeTourStore();
        var tour = EntityBuilders.BuildTour();
        var booking = BookingTestHelpers.AddSingleCustomerBooking(tour).Value.ShouldNotBeNull();
        tour.CancelBooking(booking.Id).IsSuccess.ShouldBeTrue();
        tourStore.AddExistingTour(tour);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new ConfirmBookingCommandHandler(tourStore, unitOfWork);

        // Act
        var result = await handler.Handle(new ConfirmBookingCommand(booking.Id), TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(BookingErrors.InvalidStatusTransition(BookingStatus.Cancelled, BookingStatus.Confirmed));
        booking.Status.ShouldBe(BookingStatus.Cancelled);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Deleting_a_confirmed_booking_returns_the_domain_rejection_and_keeps_the_booking()
    {
        // Arrange
        var tourStore = new FakeTourStore();
        var tour = EntityBuilders.BuildTour();
        var booking = BookingTestHelpers.AddSingleCustomerBooking(tour).Value.ShouldNotBeNull();
        tour.ConfirmBooking(booking.Id).IsSuccess.ShouldBeTrue();
        tourStore.AddExistingTour(tour);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new DeleteBookingCommandHandler(tourStore, unitOfWork);

        // Act
        var result = await handler.Handle(new DeleteBookingCommand(booking.Id), TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(TourErrors.CannotRemoveNonPendingBooking(BookingStatus.Confirmed));
        tour.Bookings.ShouldHaveSingleItem().ShouldBeSameAs(booking);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}
