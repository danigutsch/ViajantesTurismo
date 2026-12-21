using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Bookings.CreateBooking;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Shared;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Bookings.CreateBooking;

public sealed class CreateBookingCommandHandlerOutcomeTests
{
    [Fact]
    public async Task Handle_returns_tour_not_found_without_persisting_when_the_tour_is_missing()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreateBookingCommandHandler(
            new FakeTourStore(), new FakeCustomerStore(), unitOfWork, new FakeTimeProvider(DateTimeOffset.UnixEpoch));
        var command = new CreateBookingCommand(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), BikeTypeDto.Regular,
            null, null, RoomTypeDto.DoubleOccupancy, DiscountTypeDto.None, 0m, null, null);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.ErrorDetails.ShouldBe(TourErrors.TourNotFound().ErrorDetails);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_returns_customer_not_found_without_booking_when_the_principal_is_missing()
    {
        // Arrange
        var scenario = CreateBookingScenario.WithTour();
        var command = scenario.CommandFor(Guid.CreateVersion7());

        // Act
        var result = await scenario.Handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.ErrorDetails.ShouldBe(CustomerErrors.CustomerNotFound().ErrorDetails);
        scenario.Tour.Bookings.ShouldBeEmpty();
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_returns_customer_not_found_without_booking_when_the_companion_is_missing()
    {
        // Arrange
        var scenario = CreateBookingScenario.WithTour();
        var principal = scenario.AddCustomer();
        var command = scenario.CommandFor(principal.Id) with
        {
            CompanionCustomerId = Guid.CreateVersion7(),
            CompanionBikeType = BikeTypeDto.EBike,
        };

        // Act
        var result = await scenario.Handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.ErrorDetails.ShouldBe(CustomerErrors.CustomerNotFound().ErrorDetails);
        scenario.Tour.Bookings.ShouldBeEmpty();
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_books_an_existing_companion_with_the_requested_bike()
    {
        // Arrange
        var scenario = CreateBookingScenario.WithTour();
        var principal = scenario.AddCustomer();
        var companion = scenario.AddCustomer();
        var command = scenario.CommandFor(principal.Id) with
        {
            CompanionCustomerId = companion.Id,
            CompanionBikeType = BikeTypeDto.EBike,
            Notes = "Anniversary trip",
        };

        // Act
        var result = await scenario.Handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(command.BookingId);
        var booking = scenario.Tour.Bookings.ShouldHaveSingleItem();
        booking.Id.ShouldBe(command.BookingId);
        booking.CompanionCustomer.ShouldNotBeNull().CustomerId.ShouldBe(companion.Id);
        booking.CompanionCustomer.BikeType.ShouldBe(BikeType.EBike);
        booking.Notes.ShouldBe("Anniversary trip");
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_reports_a_repeated_command_as_already_created_without_adding_or_persisting()
    {
        // Arrange
        var scenario = CreateBookingScenario.WithTour();
        var principal = scenario.AddCustomer();
        var command = scenario.CommandFor(principal.Id);
        var first = await scenario.Handler.Handle(command, TestContext.Current.CancellationToken);

        // Act
        var retried = await scenario.Handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        retried.ErrorDetails.ShouldBe(CreationResults.AlreadyCreated().ErrorDetails);
        scenario.Tour.Bookings.ShouldHaveSingleItem();
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_returns_the_domain_rejection_without_booking_or_persisting()
    {
        // Arrange
        var scenario = CreateBookingScenario.WithTour();
        var principal = scenario.AddCustomer();
        var command = scenario.CommandFor(principal.Id) with
        {
            DiscountType = DiscountTypeDto.Percentage,
            DiscountAmount = 150m,
            DiscountReason = "Too generous",
        };

        // Act
        var result = await scenario.Handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Tour.Bookings.ShouldBeEmpty();
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_refuses_a_booking_for_an_erased_customer(bool principalErased)
    {
        // Arrange
        var scenario = CreateBookingScenario.WithTour();
        var principal = scenario.AddCustomer();
        var companion = scenario.AddCustomer();
        var erased = principalErased ? principal : companion;
        erased.Anonymize(DateTimeOffset.UnixEpoch).IsSuccess.ShouldBeTrue();
        var command = scenario.CommandFor(principal.Id) with
        {
            CompanionCustomerId = companion.Id,
            CompanionBikeType = BikeTypeDto.EBike,
        };

        // Act
        var result = await scenario.Handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.ErrorDetails.ShouldBe(CustomerErrors.AnonymizedCustomerCannotBeBooked().ErrorDetails);
        scenario.Tour.Bookings.ShouldBeEmpty();
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}
