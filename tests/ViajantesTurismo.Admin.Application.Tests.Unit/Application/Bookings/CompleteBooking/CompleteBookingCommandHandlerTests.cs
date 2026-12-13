using ViajantesTurismo.Admin.Application.Bookings.CompleteBooking;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Bookings.CompleteBooking;

public sealed class CompleteBookingCommandHandlerTests
{
    [Fact]
    public async Task Handle_completes_a_confirmed_booking_and_persists()
    {
        // Arrange
        var tourStore = new FakeTourStore();
        var tour = EntityBuilders.BuildTour();
        var booking = BookingTestHelpers.AddSingleCustomerBooking(tour).Value.ShouldNotBeNull();
        tour.ConfirmBooking(booking.Id).IsSuccess.ShouldBeTrue();
        tourStore.AddExistingTour(tour);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CompleteBookingCommandHandler(tourStore, unitOfWork);

        // Act
        var result = await handler.Handle(
            new CompleteBookingCommand(booking.Id),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        booking.Status.ShouldBe(BookingStatus.Completed);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_returns_not_found_without_persisting_when_booking_is_missing()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CompleteBookingCommandHandler(new FakeTourStore(), unitOfWork);

        // Act
        var result = await handler.Handle(
            new CompleteBookingCommand(Guid.CreateVersion7()),
            TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(BookingErrors.BookingNotFound());
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_returns_the_domain_rejection_without_persisting_when_the_booking_is_not_confirmed()
    {
        // Arrange
        var tourStore = new FakeTourStore();
        var tour = EntityBuilders.BuildTour();
        var booking = BookingTestHelpers.AddSingleCustomerBooking(tour).Value.ShouldNotBeNull();
        tourStore.AddExistingTour(tour);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CompleteBookingCommandHandler(tourStore, unitOfWork);

        // Act
        var result = await handler.Handle(
            new CompleteBookingCommand(booking.Id),
            TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(BookingErrors.CannotCompleteWithoutConfirmation());
        booking.Status.ShouldBe(BookingStatus.Pending);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}
