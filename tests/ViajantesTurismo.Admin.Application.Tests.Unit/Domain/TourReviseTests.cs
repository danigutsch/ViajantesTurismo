using SharedKernel.BuildingBlocks;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain;

public sealed class TourReviseTests
{
    [Fact]
    public void Revise_applies_every_change_when_all_values_are_valid()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var startDate = tour.Schedule.StartDate.AddDays(30);
        var definition = new TourDefinition(
            "REVISED2027",
            "Revised Tour",
            startDate,
            startDate.AddDays(9),
            2_500m,
            400m,
            150m,
            250m,
            tour.Pricing.Currency,
            2,
            12,
            ["Guide", "Hotel"]);

        // Act
        var result = tour.Revise(definition);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        tour.Identifier.ShouldBe("REVISED2027");
        tour.Name.ShouldBe("Revised Tour");
        tour.Schedule.StartDate.ShouldBe(startDate);
        tour.Pricing.BasePrice.ShouldBe(2_500m);
        tour.Capacity.MaxCustomers.ShouldBe(12);
        tour.IncludedServices.ShouldBe(["Guide", "Hotel"]);
    }

    [Fact]
    public void Revise_leaves_the_tour_unchanged_when_any_value_is_invalid()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var originalName = tour.Name;
        var originalSchedule = tour.Schedule;
        var originalPricing = tour.Pricing;
        var definition = new TourDefinition(
            tour.Identifier,
            "Renamed Tour",
            tour.Schedule.StartDate,
            tour.Schedule.EndDate,
            2_500m,
            tour.Pricing.SingleRoomSupplementPrice,
            tour.Pricing.RegularBikePrice,
            tour.Pricing.EBikePrice,
            tour.Pricing.Currency,
            0,
            0,
            tour.IncludedServices);

        // Act
        var result = tour.Revise(definition);

        // Assert
        result.IsFailure.ShouldBeTrue();
        tour.Name.ShouldBe(originalName);
        tour.Schedule.ShouldBe(originalSchedule);
        tour.Pricing.ShouldBe(originalPricing);
    }

    [Theory]
    [InlineData("identifier")]
    [InlineData("currency")]
    public void Revise_conflicts_when_it_would_change_the_identifier_or_currency_of_a_tour_with_bookings(string changed)
    {
        // Arrange
        var tour = EntityBuilders.BuildTour(new TourOptions(Pricing: new TourPricingOptions(Currency: Currency.Eur)));
        BookingTestHelpers.AddSingleCustomerBooking(tour).IsSuccess.ShouldBeTrue();
        var identifier = tour.Identifier;
        var current = TourDefinitionTestData.CurrentDefinition(tour);
        var definition = changed == "identifier"
            ? current with
            {
                Identifier = "ANOTHER2031",
                Name = "Renamed Tour"
            }
            : current with
            {
                Name = "Renamed Tour",
                Pricing = current.Pricing with
                {
                    Currency = Currency.Brl
                }
            };

        // Act
        var result = tour.Revise(definition);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        tour.Identifier.ShouldBe(identifier);
        tour.Pricing.Currency.ShouldBe(Currency.Eur);
        tour.Name.ShouldNotBe("Renamed Tour");
    }

    [Theory]
    [InlineData("end-before-start", "schedule")]
    [InlineData("shorter-than-the-minimum-duration", "schedule")]
    [InlineData("capacity-below-the-booked-customers", "maxCustomers")]
    public void Revise_reports_the_invalid_schedule_or_capacity_and_keeps_the_tour(string invalid, string expectedField)
    {
        // Arrange
        var tour = EntityBuilders.BuildTour(new TourOptions(Capacity: new TourCapacityOptions(MinCustomers: 1, MaxCustomers: 10)));
        BookingTestHelpers.CreateConfirmedSingleBookings(tour, 3);
        var schedule = tour.Schedule;
        var capacity = tour.Capacity;
        var current = TourDefinitionTestData.CurrentDefinition(tour);
        var definition = invalid switch
        {
            "end-before-start" => current with { Schedule = new TourScheduleDefinition(schedule.StartDate, schedule.StartDate.AddDays(-1)) },
            "shorter-than-the-minimum-duration" => current with { Schedule = new TourScheduleDefinition(schedule.StartDate, schedule.StartDate.AddDays(2)) },
            "capacity-below-the-booked-customers" => current with { Capacity = new TourCapacityDefinition(1, 2) },
            _ => throw new ArgumentOutOfRangeException(nameof(invalid))
        };

        // Act
        var result = tour.Revise(definition);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([expectedField]);
        tour.Schedule.ShouldBe(schedule);
        tour.Capacity.ShouldBe(capacity);
    }

    [Theory]
    [InlineData("details")]
    [InlineData("currency")]
    [InlineData("capacity")]
    public void A_single_aspect_update_with_an_invalid_value_is_rejected_and_keeps_the_tour(string aspect)
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var name = tour.Name;
        var pricing = tour.Pricing;
        var capacity = tour.Capacity;

        // Act
        var result = aspect switch
        {
            "details" => tour.UpdateDetails(tour.Identifier, " "),
            "currency" => tour.UpdateCurrency(Currency.Create("GBP").Value),
            "capacity" => tour.UpdateCapacity(0, 0),
            _ => throw new ArgumentOutOfRangeException(nameof(aspect))
        };

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        tour.Name.ShouldBe(name);
        tour.Pricing.ShouldBe(pricing);
        tour.Capacity.ShouldBe(capacity);
    }

    [Fact]
    public void Tour_schedule_pricing_and_capacity_compare_by_value()
    {
        // Arrange
        var options = new TourOptions(Capacity: new TourCapacityOptions(MinCustomers: 2, MaxCustomers: 10));
        var tour = EntityBuilders.BuildTour(options);
        var same = EntityBuilders.BuildTour(options);
        var other = EntityBuilders.BuildTour(options);

        // Act
        var revised = other.Revise(TourDefinitionTestData.CurrentDefinition(other) with
        {
            Schedule = new TourScheduleDefinition(other.Schedule.StartDate.AddDays(1), other.Schedule.EndDate.AddDays(1)),
            Pricing = new TourPricingDefinition(other.Pricing.BasePrice + 1m, other.Pricing.SingleRoomSupplementPrice, other.Pricing.RegularBikePrice,
                other.Pricing.EBikePrice, other.Pricing.Currency),
            Capacity = new TourCapacityDefinition(2, 11)
        });

        // Assert
        revised.IsSuccess.ShouldBeTrue();
        tour.Schedule.ShouldBe(same.Schedule);
        tour.Pricing.ShouldBe(same.Pricing);
        tour.Capacity.ShouldBe(same.Capacity);
        tour.Schedule.ShouldNotBe(other.Schedule);
        tour.Pricing.ShouldNotBe(other.Pricing);
        tour.Capacity.ShouldNotBe(other.Capacity);
    }
}
