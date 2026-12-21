using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Bookings.ConfirmBooking;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Bookings.ConfirmBooking;

public sealed class ConfirmBookingCommandHandlerTests
{
    [Fact]
    public async Task Handle_confirms_an_existing_booking_and_persists()
    {
        // Arrange
        var scenario = StoredTourScenario.WithPendingBooking();
        var handler = new ConfirmBookingCommandHandler(scenario.Tours, scenario.UnitOfWork);

        // Act
        var result = await handler.Handle(
            new ConfirmBookingCommand(scenario.Booking.Id),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Booking.IsConfirmed.ShouldBeTrue();
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_returns_not_found_without_persisting_when_booking_is_missing()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var handler = new ConfirmBookingCommandHandler(
            new FakeTourStore(),
            unitOfWork);

        // Act
        var result = await handler.Handle(
            new ConfirmBookingCommand(Guid.CreateVersion7()),
            TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}
