using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Bookings.CancelBooking;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Bookings.CancelBooking;

public sealed class CancelBookingCommandHandlerTests
{
    [Fact]
    public async Task Handle_cancels_an_existing_booking_and_persists()
    {
        // Arrange
        var scenario = StoredTourScenario.WithPendingBooking();
        var handler = new CancelBookingCommandHandler(scenario.Tours, scenario.UnitOfWork);

        // Act
        var result = await handler.Handle(
            new CancelBookingCommand(scenario.Booking.Id),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Booking.Status.ShouldBe(BookingStatus.Cancelled);
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_returns_not_found_without_persisting_when_booking_is_missing()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CancelBookingCommandHandler(new FakeTourStore(), unitOfWork);

        // Act
        var result = await handler.Handle(
            new CancelBookingCommand(Guid.CreateVersion7()),
            TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(BookingErrors.BookingNotFound());
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_returns_the_domain_rejection_without_persisting_when_the_booking_is_completed()
    {
        // Arrange
        var scenario = StoredTourScenario.WithCompletedBooking();
        var handler = new CancelBookingCommandHandler(scenario.Tours, scenario.UnitOfWork);

        // Act
        var result = await handler.Handle(
            new CancelBookingCommand(scenario.Booking.Id),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Status.ShouldNotBe(ResultStatus.NotFound);
        scenario.Booking.Status.ShouldBe(BookingStatus.Completed);
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}
