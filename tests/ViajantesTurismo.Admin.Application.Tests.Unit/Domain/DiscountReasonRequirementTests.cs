using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Shared;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain;

[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[TestScope(TestScope.Unit)]
public sealed class DiscountReasonRequirementTests
{
    [Theory]
    [InlineData(DiscountType.Percentage, 10, null)]
    [InlineData(DiscountType.Percentage, 10, "")]
    [InlineData(DiscountType.Absolute, 150, "   ")]
    public void A_discount_that_lowers_the_price_without_a_reason_is_rejected_on_the_reason_field(
        DiscountType type,
        int amount,
        string? reason)
    {
        // Act
        var result = Discount.Create(type, amount, reason);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        var errors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        errors["reason"].ShouldHaveSingleItem().ShouldBe("Reason is required when a discount is applied.");
    }

    [Fact]
    public void A_discount_with_a_reason_is_accepted()
    {
        // Act
        var result = Discount.Create(DiscountType.Absolute, 150m, "Returning customer");

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Reason.ShouldBe("Returning customer");
    }

    [Theory]
    [InlineData(DiscountType.None, 0)]
    [InlineData(DiscountType.Percentage, 0)]
    [InlineData(DiscountType.Absolute, 0)]
    public void A_discount_that_does_not_lower_the_price_needs_no_reason(DiscountType type, int amount)
    {
        // Act
        var result = Discount.Create(type, amount, null);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Reason.ShouldBeNull();
    }

    [Fact]
    public void Changing_a_booking_discount_without_a_reason_keeps_the_previous_discount()
    {
        // Arrange
        var (tour, booking) = BookingDomainTestDataFactory.CreateTourWithSingleBooking(
            new SingleBookingOptions(BikeType: BikeType.Regular, RoomType: RoomType.DoubleOccupancy),
            "Failed to create booking for discount reason test setup.");
        var priceBefore = booking.TotalPrice;

        // Act
        var result = tour.UpdateBookingDiscount(booking.Id, DiscountType.Percentage, 10m, null);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        booking.Discount.Type.ShouldBe(DiscountType.None);
        booking.TotalPrice.ShouldBe(priceBefore);
    }

    [Fact]
    public void Booking_a_tour_with_a_discount_but_no_reason_is_rejected()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var request = new TourBookingRequest(
            Guid.CreateVersion7(),
            BikeType.Regular,
            RoomType.DoubleOccupancy,
            DiscountType.Percentage,
            discountAmount: 10m);

        // Act
        var result = tour.AddBooking(Guid.CreateVersion7(), request, new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        tour.Bookings.ShouldBeEmpty();
    }

    [Fact]
    public void An_erased_discount_reason_keeps_the_discount_and_its_price()
    {
        // Arrange
        var (tour, booking) = BookingDomainTestDataFactory.CreateTourWithSingleBooking(
            new SingleBookingOptions(BikeType: BikeType.Regular, RoomType: RoomType.DoubleOccupancy),
            "Failed to create booking for discount reason test setup.");
        tour.UpdateBookingDiscount(booking.Id, DiscountType.Percentage, 10m, "Loyal customer reward").IsSuccess.ShouldBeTrue();
        var discountedPrice = booking.TotalPrice;

        // Act
        var result = tour.EraseBookingStaffText(booking.Id);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        booking.Discount.Type.ShouldBe(DiscountType.Percentage);
        booking.Discount.Amount.ShouldBe(10m);
        booking.Discount.Reason.ShouldBeNull();
        booking.TotalPrice.ShouldBe(discountedPrice);
    }
}
