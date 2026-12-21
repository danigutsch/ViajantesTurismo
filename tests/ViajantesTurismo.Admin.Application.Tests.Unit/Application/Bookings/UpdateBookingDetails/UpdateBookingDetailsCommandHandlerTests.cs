using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Bookings.UpdateBookingDetails;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Shared;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Bookings.UpdateBookingDetails;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
public sealed class UpdateBookingDetailsCommandHandlerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_adds_an_existing_companion_and_allows_removal(bool confirmed)
    {
        // Arrange
        var customers = new FakeCustomerStore();
        var companion = EntityBuilders.BuildCustomer(null);
        customers.Seed(companion);
        var scenario = confirmed ? StoredTourScenario.WithConfirmedBooking() : StoredTourScenario.WithPendingBooking();
        var handler = new UpdateBookingDetailsCommandHandler(scenario.Tours, customers, BookingDocumentHoldTestData.NoDocuments(), scenario.UnitOfWork);
        var command = new UpdateBookingDetailsCommand(scenario.Booking.Id, RoomTypeDto.DoubleOccupancy, BikeTypeDto.Regular, companion.Id, BikeTypeDto.EBike);

        // Act
        var added = await handler.Handle(command, TestContext.Current.CancellationToken);
        var assignedCompanion = scenario.Booking.CompanionCustomer;
        var removed = await handler.Handle(command with
        {
            CompanionCustomerId = null,
            CompanionBikeType = null
        }, TestContext.Current.CancellationToken);

        // Assert
        added.IsSuccess.ShouldBeTrue();
        assignedCompanion.ShouldNotBeNull();
        assignedCompanion.CustomerId.ShouldBe(companion.Id);
        removed.IsSuccess.ShouldBeTrue();
        scenario.Booking.CompanionCustomer.ShouldBeNull();
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_rejects_a_missing_companion_without_changing_or_persisting_the_booking(bool confirmed)
    {
        // Arrange
        var scenario = confirmed ? StoredTourScenario.WithConfirmedBooking() : StoredTourScenario.WithPendingBooking();
        var handler = new UpdateBookingDetailsCommandHandler(scenario.Tours, new FakeCustomerStore(), BookingDocumentHoldTestData.NoDocuments(), scenario.UnitOfWork);
        var command = new UpdateBookingDetailsCommand(scenario.Booking.Id, RoomTypeDto.DoubleOccupancy, BikeTypeDto.EBike, Guid.CreateVersion7(), BikeTypeDto.Regular);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        scenario.Booking.CompanionCustomer.ShouldBeNull();
        scenario.Booking.PrincipalCustomer.BikeType.ShouldBe(BikeType.Regular);
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_updates_an_existing_booking_and_persists()
    {
        // Arrange
        var scenario = StoredTourScenario.WithPendingBooking();
        var handler = new UpdateBookingDetailsCommandHandler(
            scenario.Tours,
            new FakeCustomerStore(),
            BookingDocumentHoldTestData.NoDocuments(),
            scenario.UnitOfWork);
        var command = new UpdateBookingDetailsCommand(
            scenario.Booking.Id,
            RoomTypeDto.DoubleOccupancy,
            BikeTypeDto.EBike,
            null,
            null);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Booking.PrincipalCustomer.BikeType.ShouldBe(BikeType.EBike);
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_returns_not_found_without_persisting_when_booking_is_missing()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateBookingDetailsCommandHandler(
            new FakeTourStore(),
            new FakeCustomerStore(),
            BookingDocumentHoldTestData.NoDocuments(),
            unitOfWork);
        var command = new UpdateBookingDetailsCommand(
            Guid.CreateVersion7(),
            RoomTypeDto.DoubleOccupancy,
            BikeTypeDto.Regular,
            null,
            null);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_refuses_an_erased_companion_without_changing_the_booking()
    {
        // Arrange
        var customers = new FakeCustomerStore();
        var companion = EntityBuilders.BuildCustomer(null);
        companion.Anonymize(DateTimeOffset.UnixEpoch).IsSuccess.ShouldBeTrue();
        customers.Seed(companion);
        var scenario = StoredTourScenario.WithPendingBooking();
        var handler = new UpdateBookingDetailsCommandHandler(scenario.Tours, customers, BookingDocumentHoldTestData.NoDocuments(), scenario.UnitOfWork);
        var command = new UpdateBookingDetailsCommand(scenario.Booking.Id, RoomTypeDto.DoubleOccupancy, BikeTypeDto.Regular, companion.Id, BikeTypeDto.EBike);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Booking.CompanionCustomer.ShouldBeNull();
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}
