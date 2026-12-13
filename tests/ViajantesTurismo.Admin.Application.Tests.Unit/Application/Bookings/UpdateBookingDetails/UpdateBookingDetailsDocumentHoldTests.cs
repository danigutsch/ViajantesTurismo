using SharedKernel.DispositionHold;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Bookings.UpdateBookingDetails;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Shared;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Bookings.UpdateBookingDetails;

/// <summary>Covers the disposition hold check of a booking details update that changes who travels.</summary>
[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
public sealed class UpdateBookingDetailsDocumentHoldTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_refuses_a_companion_change_while_a_document_of_the_booking_is_held(bool replace)
    {
        // Arrange
        var (tourStore, customers, booking) = BookingDocumentHoldTestData.CoupleBooking();
        var companionId = booking.CompanionCustomer.ShouldNotBeNull().CustomerId;
        var replacement = EntityBuilders.BuildCustomer(null);
        customers.Seed(replacement);
        var unitOfWork = new FakeUnitOfWork();
        var holds = BookingDocumentHoldTestData.HeldDocument(booking.Id, out _);
        var handler = new UpdateBookingDetailsCommandHandler(tourStore, customers, holds, unitOfWork);
        var command = new UpdateBookingDetailsCommand(
            booking.Id, RoomTypeDto.DoubleOccupancy, BikeTypeDto.Regular, replace ? replacement.Id : null, replace ? BikeTypeDto.Regular : null);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        booking.CompanionCustomer.ShouldNotBeNull().CustomerId.ShouldBe(companionId);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_updates_a_held_booking_that_keeps_its_travelers_without_checking_for_a_hold()
    {
        // Arrange
        var (tourStore, customers, booking) = BookingDocumentHoldTestData.CoupleBooking();
        var companionId = booking.CompanionCustomer.ShouldNotBeNull().CustomerId;
        var unitOfWork = new FakeUnitOfWork();
        var holds = BookingDocumentHoldTestData.HeldDocument(booking.Id, out var guard);
        var handler = new UpdateBookingDetailsCommandHandler(tourStore, customers, holds, unitOfWork);
        var command = new UpdateBookingDetailsCommand(booking.Id, RoomTypeDto.DoubleOccupancy, BikeTypeDto.EBike, companionId, BikeTypeDto.Regular);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        booking.PrincipalCustomer.BikeType.ShouldBe(BikeType.EBike);
        guard.CheckedScopes.ShouldBeEmpty();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_removes_the_companion_when_the_documents_of_the_booking_are_not_held()
    {
        // Arrange
        var (tourStore, customers, booking) = BookingDocumentHoldTestData.CoupleBooking();
        var unitOfWork = new FakeUnitOfWork();
        var guard = new FakeDispositionHoldGuard();
        var handler = new UpdateBookingDetailsCommandHandler(
            tourStore, customers, BookingDocumentHoldTestData.WithDocument(booking.Id, guard), unitOfWork);
        var command = new UpdateBookingDetailsCommand(booking.Id, RoomTypeDto.DoubleOccupancy, BikeTypeDto.Regular, null, null);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        booking.CompanionCustomer.ShouldBeNull();
        guard.CheckedScopes.ShouldHaveSingleItem().ShouldHaveSingleItem();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_changes_nothing_when_the_hold_state_of_the_documents_cannot_be_determined()
    {
        // Arrange
        var (tourStore, customers, booking) = BookingDocumentHoldTestData.CoupleBooking();
        var unitOfWork = new FakeUnitOfWork();
        var guard = new FakeDispositionHoldGuard { Failure = new DispositionHoldStateUnknownException("unknown") };
        var handler = new UpdateBookingDetailsCommandHandler(
            tourStore, customers, BookingDocumentHoldTestData.WithDocument(booking.Id, guard), unitOfWork);
        var command = new UpdateBookingDetailsCommand(booking.Id, RoomTypeDto.DoubleOccupancy, BikeTypeDto.Regular, null, null);

        // Act
        Func<Task> update = () => handler.Handle(command, TestContext.Current.CancellationToken).AsTask();
        var thrown = await update.ShouldThrow<DispositionHoldStateUnknownException>();

        // Assert
        thrown.ShouldNotBeNull();
        booking.CompanionCustomer.ShouldNotBeNull();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}
