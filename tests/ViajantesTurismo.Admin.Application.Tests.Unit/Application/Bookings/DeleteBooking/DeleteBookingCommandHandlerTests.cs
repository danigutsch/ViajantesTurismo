using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Bookings.DeleteBooking;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Bookings.DeleteBooking;

public sealed class DeleteBookingCommandHandlerTests
{
    [Fact]
    public async Task Handle_deletes_an_existing_booking_and_persists()
    {
        // Arrange
        var scenario = StoredTourScenario.WithPendingBooking();
        var handler = new DeleteBookingCommandHandler(scenario.Tours, scenario.UnitOfWork);

        // Act
        var result = await handler.Handle(
            new DeleteBookingCommand(scenario.Booking.Id),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Tour.Bookings.ShouldBeEmpty();
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_returns_not_found_without_persisting_when_booking_is_missing()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var handler = new DeleteBookingCommandHandler(
            new FakeTourStore(),
            unitOfWork);

        // Act
        var result = await handler.Handle(
            new DeleteBookingCommand(Guid.CreateVersion7()),
            TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}
