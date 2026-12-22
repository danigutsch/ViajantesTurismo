namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, "Regression")]
public sealed class BookingStatusTransitionFactsTests
{
    [Fact]
    public void Pending_booking_can_be_confirmed_cancelled_or_removed_but_not_completed()
    {
        // Arrange
        var booking = BookingDomainTestDataFactory.CreateSingleBooking();

        // Act
        var canBeConfirmed = booking.CanBeConfirmed;
        var canBeCompleted = booking.CanBeCompleted;
        var canBeCancelled = booking.CanBeCancelled;
        var canBeRemoved = booking.CanBeRemoved;

        // Assert
        canBeConfirmed.ShouldBeTrue();
        canBeCompleted.ShouldBeFalse();
        canBeCancelled.ShouldBeTrue();
        canBeRemoved.ShouldBeTrue();
    }

    [Fact]
    public void Confirmed_booking_can_be_completed_or_cancelled_but_not_confirmed_again()
    {
        // Arrange
        var (_, booking) = BookingDomainTestDataFactory.CreateTourWithConfirmedBooking();

        // Act
        var canBeConfirmed = booking.CanBeConfirmed;
        var canBeCompleted = booking.CanBeCompleted;
        var canBeCancelled = booking.CanBeCancelled;
        var canBeRemoved = booking.CanBeRemoved;

        // Assert
        canBeConfirmed.ShouldBeFalse();
        canBeCompleted.ShouldBeTrue();
        canBeCancelled.ShouldBeTrue();
        canBeRemoved.ShouldBeFalse();
    }

    [Fact]
    public void Cancelled_booking_has_no_status_transition_left()
    {
        // Arrange
        var (_, booking) = BookingDomainTestDataFactory.CreateTourWithCancelledBooking();

        // Act
        var canBeConfirmed = booking.CanBeConfirmed;
        var canBeCompleted = booking.CanBeCompleted;
        var canBeCancelled = booking.CanBeCancelled;
        var canBeRemoved = booking.CanBeRemoved;

        // Assert
        canBeConfirmed.ShouldBeFalse();
        canBeCompleted.ShouldBeFalse();
        canBeCancelled.ShouldBeFalse();
        canBeRemoved.ShouldBeFalse();
    }

    [Fact]
    public void Completed_booking_has_no_status_transition_left()
    {
        // Arrange
        var (_, booking) = BookingDomainTestDataFactory.CreateTourWithCompletedBooking();

        // Act
        var canBeConfirmed = booking.CanBeConfirmed;
        var canBeCompleted = booking.CanBeCompleted;
        var canBeCancelled = booking.CanBeCancelled;
        var canBeRemoved = booking.CanBeRemoved;

        // Assert
        canBeConfirmed.ShouldBeFalse();
        canBeCompleted.ShouldBeFalse();
        canBeCancelled.ShouldBeFalse();
        canBeRemoved.ShouldBeFalse();
    }
}
