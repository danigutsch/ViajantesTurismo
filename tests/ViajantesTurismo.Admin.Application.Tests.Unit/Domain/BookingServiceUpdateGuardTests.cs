using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Shared;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain;

public sealed class BookingServiceUpdateGuardTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Principal_bike_of_a_closed_booking_cannot_be_changed(bool completed)
    {
        // Arrange
        var booking = BookingDomainTestDataFactory.CreateSingleBooking();
        if (completed)
        {
            booking.Confirm().IsSuccess.ShouldBeTrue();
            booking.Complete().IsSuccess.ShouldBeTrue();
        }
        else
        {
            booking.Cancel().IsSuccess.ShouldBeTrue();
        }

        // Act
        var result = booking.UpdatePrincipalBike(BikeType.EBike, 200m);

        // Assert
        result.ShouldBe(BookingErrors.CannotModifyCancelledOrCompletedBooking(booking.Status));
        booking.PrincipalCustomer.BikeType.ShouldBe(BikeType.Regular);
    }

    [Fact]
    public void Principal_bike_cannot_be_cleared_from_an_open_booking()
    {
        // Arrange
        var booking = BookingDomainTestDataFactory.CreateSingleBooking();
        var priceBefore = booking.TotalPrice;

        // Act
        var result = booking.UpdatePrincipalBike(BikeType.None, 0m);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        booking.PrincipalCustomer.BikeType.ShouldBe(BikeType.Regular);
        booking.TotalPrice.ShouldBe(priceBefore);
    }

    [Fact]
    public void Services_with_an_unknown_room_type_are_rejected_without_changing_the_room()
    {
        // Arrange
        var booking = BookingDomainTestDataFactory.CreateSingleBooking();
        var unknownRoom = (RoomType)99;

        // Act
        var result = booking.UpdateServices(new BookingRoom(unknownRoom, 0m), booking.PrincipalCustomer, null);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        booking.RoomType.ShouldBe(RoomType.DoubleOccupancy);
    }

    [Fact]
    public void Absolute_discount_above_the_subtotal_is_rejected_and_keeps_the_previous_discount()
    {
        // Arrange
        var booking = BookingDomainTestDataFactory.CreateSingleBooking();
        var discount = Discount.Create(DiscountType.Absolute, booking.Subtotal + 1m, "Goodwill gesture for a delay").Value;

        // Act
        var result = booking.UpdateDiscount(discount);

        // Assert
        result.ShouldBe(DiscountErrors.AbsoluteDiscountExceedsSubtotal());
        booking.Discount.Type.ShouldBe(DiscountType.None);
    }
}
