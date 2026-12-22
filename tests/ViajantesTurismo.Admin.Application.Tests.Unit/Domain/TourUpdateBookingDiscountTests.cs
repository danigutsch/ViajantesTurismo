using ViajantesTurismo.Admin.Testing.Behavior;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain;

public class TourUpdateBookingDiscountTests
{
    [Fact]
    public void UpdateBookingDiscount_when_booking_does_not_exist_returns_not_found()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();

        // Act
        var result = tour.UpdateBookingDiscount(
            Guid.CreateVersion7(),
            DiscountType.Percentage,
            10m,
            "Seasonal sale");

        // Assert
        result.ShouldBeRefusedWithDetail(ResultStatus.NotFound, "not found in this tour");
    }

    [Fact]
    public void UpdateBookingDiscount_when_discount_type_is_invalid_returns_invalid()
    {
        // Arrange
        var (tour, _) = TourDiscountStartingStates.TourWithPendingDoubleRoomBooking();
        var booking = tour.Bookings.ShouldHaveSingleItem();

        // Act
        var result = tour.UpdateBookingDiscount(
            booking.Id,
            (DiscountType)999,
            10m,
            "Seasonal sale");

        // Assert
        result.ShouldBeRefusedWithDetail(ResultStatus.Invalid, "Invalid discount type");
    }

    [Fact]
    public void UpdateBookingDiscount_when_percentage_exceeds_maximum_returns_invalid()
    {
        // Arrange
        var (tour, booking) = TourDiscountStartingStates.TourWithPendingDoubleRoomBooking();

        // Act
        var result = tour.UpdateBookingDiscount(
            booking.Id,
            DiscountType.Percentage,
            150m,
            "Seasonal sale");

        // Assert
        result.ShouldBeRefusedWithDetail(ResultStatus.Invalid, "cannot exceed");
    }

    [Fact]
    public void UpdateBookingDiscount_when_reason_is_too_short_returns_invalid()
    {
        // Arrange
        var (tour, booking) = TourDiscountStartingStates.TourWithPendingDoubleRoomBooking();

        // Act
        var result = tour.UpdateBookingDiscount(
            booking.Id,
            DiscountType.Percentage,
            10m,
            "short");

        // Assert
        result.ShouldBeRefusedWithDetail(ResultStatus.Invalid, "at least");
    }

    [Fact]
    public void UpdateBookingDiscount_when_absolute_discount_exceeds_subtotal_returns_invalid()
    {
        // Arrange
        var (tour, booking) = TourDiscountStartingStates.TourWithPendingDoubleRoomBooking();

        // Act
        var result = tour.UpdateBookingDiscount(
            booking.Id,
            DiscountType.Absolute,
            booking.Subtotal + 1m,
            "Large manual discount");

        // Assert
        result.ShouldBeRefusedWithDetail(ResultStatus.Invalid, "cannot exceed subtotal");
    }

    [Fact]
    public void UpdateBookingDiscount_when_booking_is_cancelled_returns_conflict()
    {
        // Arrange
        var (tour, booking) = TourDiscountStartingStates.TourWithPendingDoubleRoomBooking();
        booking.Cancel().IsSuccess.ShouldBeTrue();

        // Act
        var result = tour.UpdateBookingDiscount(
            booking.Id,
            DiscountType.Percentage,
            10m,
            "Seasonal sale");

        // Assert
        result.ShouldBeRefusedWithDetail(ResultStatus.Conflict, "cannot be modified");
    }

    [Fact]
    public void UpdateBookingDiscount_when_request_is_valid_updates_discount()
    {
        // Arrange
        var (tour, booking) = TourDiscountStartingStates.TourWithPendingDoubleRoomBooking();

        // Act
        var result = tour.UpdateBookingDiscount(
            booking.Id,
            DiscountType.Percentage,
            10m,
            "Seasonal sale");

        // Assert
        result.IsSuccess.ShouldBeTrue();
        booking.Discount.Type.ShouldBe(DiscountType.Percentage);
        booking.Discount.Amount.ShouldBe(10m);
        booking.Discount.Reason.ShouldBe("Seasonal sale");
    }

}
