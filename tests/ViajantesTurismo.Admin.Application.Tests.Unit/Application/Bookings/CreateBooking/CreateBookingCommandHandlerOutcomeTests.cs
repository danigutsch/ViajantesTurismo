using ViajantesTurismo.Admin.Application.Bookings.CreateBooking;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Shared;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;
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
        var tour = EntityBuilders.BuildTour();
        var tours = new FakeTourStore();
        tours.Add(tour);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreateBookingCommandHandler(
            tours, new FakeCustomerStore(), unitOfWork, new FakeTimeProvider(DateTimeOffset.UnixEpoch));
        var command = new CreateBookingCommand(Guid.CreateVersion7(), tour.Id, Guid.CreateVersion7(), BikeTypeDto.Regular,
            null, null, RoomTypeDto.DoubleOccupancy, DiscountTypeDto.None, 0m, null, null);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.ErrorDetails.ShouldBe(CustomerErrors.CustomerNotFound().ErrorDetails);
        tour.Bookings.ShouldBeEmpty();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_returns_customer_not_found_without_booking_when_the_companion_is_missing()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var tours = new FakeTourStore();
        tours.Add(tour);
        var principal = EntityBuilders.BuildCustomer(null);
        var customers = new FakeCustomerStore();
        customers.Add(principal);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreateBookingCommandHandler(
            tours, customers, unitOfWork, new FakeTimeProvider(DateTimeOffset.UnixEpoch));
        var command = new CreateBookingCommand(Guid.CreateVersion7(), tour.Id, principal.Id, BikeTypeDto.Regular,
            Guid.CreateVersion7(), BikeTypeDto.EBike, RoomTypeDto.DoubleOccupancy, DiscountTypeDto.None, 0m, null, null);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.ErrorDetails.ShouldBe(CustomerErrors.CustomerNotFound().ErrorDetails);
        tour.Bookings.ShouldBeEmpty();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_books_an_existing_companion_with_the_requested_bike()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var tours = new FakeTourStore();
        tours.Add(tour);
        var principal = EntityBuilders.BuildCustomer(null);
        var companion = EntityBuilders.BuildCustomer(null);
        var customers = new FakeCustomerStore();
        customers.Add(principal);
        customers.Add(companion);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreateBookingCommandHandler(
            tours, customers, unitOfWork, new FakeTimeProvider(DateTimeOffset.UnixEpoch));
        var command = new CreateBookingCommand(Guid.CreateVersion7(), tour.Id, principal.Id, BikeTypeDto.Regular,
            companion.Id, BikeTypeDto.EBike, RoomTypeDto.DoubleOccupancy, DiscountTypeDto.None, 0m, null, "Anniversary trip");

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(command.BookingId);
        var booking = tour.Bookings.ShouldHaveSingleItem();
        booking.Id.ShouldBe(command.BookingId);
        booking.CompanionCustomer.ShouldNotBeNull().CustomerId.ShouldBe(companion.Id);
        booking.CompanionCustomer.BikeType.ShouldBe(BikeType.EBike);
        booking.Notes.ShouldBe("Anniversary trip");
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_reports_a_repeated_command_as_already_created_without_adding_or_persisting()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var tours = new FakeTourStore();
        tours.Add(tour);
        var principal = EntityBuilders.BuildCustomer(null);
        var customers = new FakeCustomerStore();
        customers.Add(principal);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreateBookingCommandHandler(
            tours, customers, unitOfWork, new FakeTimeProvider(DateTimeOffset.UnixEpoch));
        var command = new CreateBookingCommand(Guid.CreateVersion7(), tour.Id, principal.Id, BikeTypeDto.Regular,
            null, null, RoomTypeDto.DoubleOccupancy, DiscountTypeDto.None, 0m, null, null);
        var first = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Act
        var retried = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        retried.ErrorDetails.ShouldBe(CreationErrors.AlreadyCreated().ErrorDetails);
        tour.Bookings.ShouldHaveSingleItem();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_returns_the_domain_rejection_without_booking_or_persisting()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var tours = new FakeTourStore();
        tours.Add(tour);
        var principal = EntityBuilders.BuildCustomer(null);
        var customers = new FakeCustomerStore();
        customers.Add(principal);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreateBookingCommandHandler(
            tours, customers, unitOfWork, new FakeTimeProvider(DateTimeOffset.UnixEpoch));
        var command = new CreateBookingCommand(Guid.CreateVersion7(), tour.Id, principal.Id, BikeTypeDto.Regular,
            null, null, RoomTypeDto.DoubleOccupancy, DiscountTypeDto.Percentage, 150m, "Too generous", null);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        tour.Bookings.ShouldBeEmpty();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_refuses_a_booking_for_an_erased_customer(bool principalErased)
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var tours = new FakeTourStore();
        tours.Add(tour);
        var principal = EntityBuilders.BuildCustomer(null);
        var companion = EntityBuilders.BuildCustomer(null);
        var erased = principalErased ? principal : companion;
        erased.Anonymize(DateTimeOffset.UnixEpoch).IsSuccess.ShouldBeTrue();
        var customers = new FakeCustomerStore();
        customers.Add(principal);
        customers.Add(companion);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreateBookingCommandHandler(
            tours, customers, unitOfWork, new FakeTimeProvider(DateTimeOffset.UnixEpoch));
        var command = new CreateBookingCommand(Guid.CreateVersion7(), tour.Id, principal.Id, BikeTypeDto.Regular,
            companion.Id, BikeTypeDto.EBike, RoomTypeDto.DoubleOccupancy, DiscountTypeDto.None, 0m, null, null);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.ErrorDetails.ShouldBe(CustomerErrors.AnonymizedCustomerCannotBeBooked().ErrorDetails);
        tour.Bookings.ShouldBeEmpty();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}
