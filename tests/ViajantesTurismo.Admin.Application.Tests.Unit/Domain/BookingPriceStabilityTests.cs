using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Domain.Shared;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain;

/// <summary>Protects the prices a booking was sold at: totals in whole cents, and no repricing of unchanged items.</summary>
public sealed class BookingPriceStabilityTests
{
    private static readonly DateTimeOffset Now = new(2030, 1, 2, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Gets subtotals with a percentage whose exact discount has a fraction of a cent.</summary>
    public static TheoryData<decimal, decimal, decimal> FractionalDiscounts => new()
    {
        { 1299.00m, 12.5m, 162.38m },
        { 100.10m, 5m, 5.01m },
        { 99.99m, 33.33m, 33.33m }
    };

    [Theory]
    [MemberData(nameof(FractionalDiscounts))]
    public void A_percentage_discount_is_rounded_to_cents_away_from_zero(decimal subtotal, decimal percentage, decimal expected)
    {
        // Arrange
        var discount = Discount.Create(DiscountType.Percentage, percentage, "Early bird discount").Value;

        // Act
        var amount = discount.CalculateDiscountAmount(subtotal);

        // Assert
        amount.ShouldBe(expected);
    }

    [Fact]
    public void A_booking_with_a_fractional_percentage_discount_can_have_a_payment_schedule()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour(new TourOptions(
            Pricing: new TourPricingOptions(BasePrice: 1199m, RegularBikePrice: 100m, Currency: Currency.Eur)));
        var booking = BookingTestHelpers.AddSingleCustomerBooking(tour, new SingleBookingOptions(
            Discount: new BookingDiscountDefinition(DiscountType.Percentage, 12.5m, "Early bird discount"))).Value;
        var installment = PaymentInstallment.Create(booking.TotalPrice, DateOnly.FromDateTime(Now.UtcDateTime).AddDays(7)).Value;

        // Act
        var result = tour.DraftBookingPaymentSchedule(booking.Id, 0, booking.TotalPrice, [installment], "owner", Now);

        // Assert
        booking.TotalPrice.ShouldBe(1136.62m);
        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Adding_a_companion_keeps_the_sold_room_and_bike_prices()
    {
        // Arrange
        var (tour, booking) = BookingDomainTestDataFactory.CreateTourWithSingleBooking();
        BookingDomainTestDataFactory.RaisePrices(tour);

        // Act
        var result = tour.UpdateBookingDetails(
            booking.Id, RoomType.DoubleOccupancy, BikeType.Regular, Guid.CreateVersion7(), BikeType.EBike);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        booking.PrincipalCustomer.BikePrice.ShouldBe(100m);
        booking.CompanionCustomer.ShouldNotBeNull().BikePrice.ShouldBe(260m);
    }

    [Fact]
    public void Changing_only_the_principal_bike_keeps_the_sold_single_room_cost()
    {
        // Arrange
        var (tour, booking) = BookingDomainTestDataFactory.CreateTourWithSingleBooking(
            new SingleBookingOptions(RoomType: RoomType.SingleOccupancy));
        BookingDomainTestDataFactory.RaisePrices(tour);

        // Act
        var result = tour.UpdateBookingDetails(booking.Id, RoomType.SingleOccupancy, BikeType.EBike, null, null);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        booking.RoomAdditionalCost.ShouldBe(500m);
        booking.PrincipalCustomer.BikePrice.ShouldBe(260m);
    }

    [Fact]
    public void Changing_only_the_principal_bike_keeps_the_sold_companion_bike_price()
    {
        // Arrange
        var (tour, booking) = BookingDomainTestDataFactory.CreateTourWithDoubleBooking(
            new DoubleBookingOptions(PrincipalBikeType: BikeType.Regular, CompanionBikeType: BikeType.EBike));
        var companionId = booking.CompanionCustomer.ShouldNotBeNull().CustomerId;
        BookingDomainTestDataFactory.RaisePrices(tour);

        // Act
        var result = tour.UpdateBookingDetails(booking.Id, RoomType.DoubleOccupancy, BikeType.EBike, companionId, BikeType.EBike);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        booking.PrincipalCustomer.BikePrice.ShouldBe(260m);
        booking.CompanionCustomer.ShouldNotBeNull().BikePrice.ShouldBe(200m);
    }

    [Fact]
    public void Changed_room_bike_and_companion_take_the_current_tour_prices()
    {
        // Arrange
        var (tour, booking) = BookingDomainTestDataFactory.CreateTourWithDoubleBooking(
            new DoubleBookingOptions(PrincipalBikeType: BikeType.Regular, CompanionBikeType: BikeType.EBike));
        BookingDomainTestDataFactory.RaisePrices(tour);

        // Act
        var replaced = tour.UpdateBookingDetails(
            booking.Id, RoomType.DoubleOccupancy, BikeType.Regular, Guid.CreateVersion7(), BikeType.EBike);
        var replacementPrice = booking.CompanionCustomer.ShouldNotBeNull().BikePrice;
        var single = tour.UpdateBookingDetails(booking.Id, RoomType.SingleOccupancy, BikeType.EBike, null, null);

        // Assert
        replaced.IsSuccess.ShouldBeTrue();
        replacementPrice.ShouldBe(260m);
        single.IsSuccess.ShouldBeTrue();
        booking.RoomAdditionalCost.ShouldBe(650m);
        booking.PrincipalCustomer.BikePrice.ShouldBe(260m);
    }
}
