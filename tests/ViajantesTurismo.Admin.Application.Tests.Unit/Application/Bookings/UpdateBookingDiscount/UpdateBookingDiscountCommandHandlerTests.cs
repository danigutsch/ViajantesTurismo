using ViajantesTurismo.Admin.Application.Bookings.UpdateBookingDiscount;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Bookings.UpdateBookingDiscount;

public sealed class UpdateBookingDiscountCommandHandlerTests
{
    [Fact]
    public async Task Handle_applies_the_discount_to_an_existing_booking_and_persists()
    {
        // Arrange
        var scenario = StoredTourScenario.WithPendingBooking();
        var fullPrice = scenario.Booking.TotalPrice;
        var handler = new UpdateBookingDiscountCommandHandler(scenario.Tours, scenario.UnitOfWork);

        // Act
        var result = await handler.Handle(
            new UpdateBookingDiscountCommand(scenario.Booking.Id, DiscountTypeDto.Percentage, 10m, "Returning guest"),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Booking.Discount.Type.ShouldBe(DiscountType.Percentage);
        scenario.Booking.Discount.Amount.ShouldBe(10m);
        scenario.Booking.Discount.Reason.ShouldBe("Returning guest");
        scenario.Booking.TotalPrice.ShouldBe(fullPrice * 0.9m);
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_returns_not_found_without_persisting_when_booking_is_missing()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateBookingDiscountCommandHandler(new FakeTourStore(), unitOfWork);

        // Act
        var result = await handler.Handle(
            new UpdateBookingDiscountCommand(Guid.CreateVersion7(), DiscountTypeDto.Absolute, 5m, "Goodwill gesture"),
            TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(BookingErrors.BookingNotFound());
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_returns_the_domain_rejection_without_changing_or_persisting_the_discount()
    {
        // Arrange
        var scenario = StoredTourScenario.WithPendingBooking();
        var handler = new UpdateBookingDiscountCommandHandler(scenario.Tours, scenario.UnitOfWork);

        // Act
        var result = await handler.Handle(
            new UpdateBookingDiscountCommand(scenario.Booking.Id, DiscountTypeDto.Percentage, 150m, "Too generous"),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Booking.Discount.Type.ShouldBe(DiscountType.None);
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}
