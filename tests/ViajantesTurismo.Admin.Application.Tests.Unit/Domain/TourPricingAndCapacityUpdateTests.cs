using SharedKernel.BuildingBlocks;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain;

public sealed class TourPricingAndCapacityUpdateTests
{
    [Fact]
    public void Currency_of_a_tour_with_bookings_cannot_be_changed_through_a_pricing_update()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        BookingTestHelpers.AddSingleCustomerBooking(tour).IsSuccess.ShouldBeTrue();

        // Act
        var result = tour.UpdatePricing(550m, 110m, 220m, Currency.Eur);

        // Assert
        result.ShouldBe(TourErrors.CurrencyCannotBeChangedWithBookings());
        tour.Pricing.Currency.ShouldBe(Currency.Usd);
        tour.Pricing.SingleRoomSupplementPrice.ShouldBe(500m);
    }

    [Fact]
    public void Currency_of_a_tour_without_bookings_changes_with_its_prices()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();

        // Act
        var result = tour.UpdatePricing(550m, 110m, 220m, Currency.Eur);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        tour.Pricing.Currency.ShouldBe(Currency.Eur);
        tour.Pricing.SingleRoomSupplementPrice.ShouldBe(550m);
        tour.Pricing.RegularBikePrice.ShouldBe(110m);
        tour.Pricing.EBikePrice.ShouldBe(220m);
    }

    [Fact]
    public void Prices_of_a_tour_with_bookings_can_change_while_the_currency_stays()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        BookingTestHelpers.AddSingleCustomerBooking(tour).IsSuccess.ShouldBeTrue();

        // Act
        var result = tour.UpdatePricing(550m, 110m, 220m, Currency.Usd);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        tour.Pricing.EBikePrice.ShouldBe(220m);
    }

    [Fact]
    public void Capacity_whose_minimum_exceeds_its_maximum_is_rejected_and_keeps_the_previous_limits()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();

        // Act
        var result = tour.UpdateCapacity(10, 5);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        tour.Capacity.MinCustomers.ShouldBe(4);
        tour.Capacity.MaxCustomers.ShouldBe(12);
    }
}
