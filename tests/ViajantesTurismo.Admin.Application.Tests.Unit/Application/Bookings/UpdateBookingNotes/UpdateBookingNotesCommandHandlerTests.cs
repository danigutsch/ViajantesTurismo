using ViajantesTurismo.Admin.Application.Bookings.UpdateBookingNotes;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Bookings.UpdateBookingNotes;

public sealed class UpdateBookingNotesCommandHandlerTests
{
    [Fact]
    public async Task Handle_replaces_the_notes_of_an_existing_booking_and_persists()
    {
        // Arrange
        var tourStore = new FakeTourStore();
        var tour = EntityBuilders.BuildTour();
        var booking = BookingTestHelpers.AddSingleCustomerBooking(tour).Value.ShouldNotBeNull();
        tourStore.AddExistingTour(tour);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateBookingNotesCommandHandler(tourStore, unitOfWork);

        // Act
        var result = await handler.Handle(
            new UpdateBookingNotesCommand(booking.Id, "Needs a late check-in"),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        booking.Notes.ShouldBe("Needs a late check-in");
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_returns_not_found_without_persisting_when_booking_is_missing()
    {
        // Arrange
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateBookingNotesCommandHandler(new FakeTourStore(), unitOfWork);

        // Act
        var result = await handler.Handle(
            new UpdateBookingNotesCommand(Guid.CreateVersion7(), "Any note"),
            TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(BookingErrors.BookingNotFound());
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_returns_the_length_rejection_without_changing_or_persisting_the_notes()
    {
        // Arrange
        var tourStore = new FakeTourStore();
        var tour = EntityBuilders.BuildTour();
        var booking = BookingTestHelpers.AddSingleCustomerBooking(
            tour,
            new SingleBookingOptions(SpecialRequests: "Original note")).Value.ShouldNotBeNull();
        tourStore.AddExistingTour(tour);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateBookingNotesCommandHandler(tourStore, unitOfWork);
        var tooLong = new string('n', AdminDomainLimits.MaxBookingNotesLength + 1);

        // Act
        var result = await handler.Handle(
            new UpdateBookingNotesCommand(booking.Id, tooLong),
            TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(BookingErrors.InvalidNotesLength(AdminDomainLimits.MaxBookingNotesLength, tooLong.Length));
        booking.Notes.ShouldBe("Original note");
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}
