using SharedKernel.BuildingBlocks;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Shared;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Payments;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain;

public sealed class TourCapacityAndCurrencyGuardTests
{
    [Fact]
    public void A_capacity_whose_minimum_exceeds_its_maximum_is_refused_and_the_capacity_is_kept()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var before = tour.Capacity;

        // Act
        var result = tour.UpdateCapacity(8, 4);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        tour.Capacity.ShouldBe(before);
    }

    [Fact]
    public void A_retired_tour_reports_no_catalog_retirement_until_one_is_applied()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();

        // Act
        var retired = tour.Retire(Guid.CreateVersion7(), "owner", new DateTimeOffset(2030, 1, 5, 14, 0, 0, TimeSpan.Zero));

        // Assert
        retired.IsSuccess.ShouldBeTrue();
        tour.RetiredAt.ShouldNotBeNull();
        tour.CatalogRetirementAppliedAt.ShouldBeNull();
    }

    [Fact]
    public void Only_the_first_answer_to_the_accepted_retirement_completes_it()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour();
        var retirementId = Guid.CreateVersion7();
        var appliedAt = new DateTimeOffset(2030, 1, 5, 15, 0, 0, TimeSpan.FromHours(1));
        tour.Retire(retirementId, "owner", appliedAt.AddHours(-1)).IsSuccess.ShouldBeTrue();

        // Act
        tour.RecordCatalogRetirement(Guid.CreateVersion7(), appliedAt);
        var afterOtherRetirement = tour.CatalogRetirementAppliedAt;
        tour.RecordCatalogRetirement(retirementId, appliedAt);
        tour.RecordCatalogRetirement(retirementId, appliedAt.AddDays(1));

        // Assert
        afterOtherRetirement.ShouldBeNull();
        tour.CatalogRetirementAppliedAt.ShouldBe(appliedAt.ToUniversalTime());
    }

    [Fact]
    public void A_discount_on_a_booking_with_a_companion_reprices_both_travelers()
    {
        // Arrange
        var (tour, booking) = BookingDomainTestDataFactory.CreateTourWithDoubleBooking();
        var before = booking.TotalPrice;

        // Act
        var result = tour.UpdateBookingDiscount(booking.Id, DiscountType.Percentage, 10m, "Seasonal sale");

        // Assert
        result.IsSuccess.ShouldBeTrue();
        booking.CompanionCustomer.ShouldNotBeNull();
        booking.TotalPrice.ShouldBe(before * 0.9m);
    }

    [Fact]
    public void A_tour_that_is_not_priced_in_euros_cannot_issue_a_payment_instruction()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour(new TourOptions(Pricing: new TourPricingOptions(BasePrice: 99m, RegularBikePrice: 1m, Currency: Currency.Usd)));
        var booking = tour.AddBooking(Guid.CreateVersion7(), TourBookingRequest.CreateSingle(Guid.CreateVersion7(), BikeType.Regular, RoomType.DoubleOccupancy), PaymentScenario.Now.UtcDateTime).Value;

        // Act
        var result = tour.CreateBookingPaymentInstruction(
            booking.Id, FinancialHistoryTestData.VerifiedEuroAccount(), [Guid.CreateVersion7()], null, "reference", PaymentScenario.Now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        booking.FinancialHistory.ShouldBeNull();
    }

    [Theory]
    [InlineData("another-booking")]
    [InlineData("revised-account-not-verified-again")]
    [InlineData("clock-before-the-instruction")]
    public void A_frozen_instruction_is_delivered_only_for_its_own_booking_and_verified_account_revision_after_it_was_created(string change)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var now = PaymentScenario.Now;
        var account = FinancialHistoryTestData.VerifiedEuroAccount();
        var instruction = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, account, [installment.Id], null, "reference", now).Value;
        var other = new PaymentScenario();
        other.ApproveSchedule();
        var deliverableBefore = instruction.CanDeliver(scenario.History, scenario.Booking.TotalPrice, scenario.Booking.Status, account, now);
        if (change == "revised-account-not-verified-again")
        {
            account.Revise(account.Version, "EUR", account.Current.Recipient, "owner", now).IsSuccess.ShouldBeTrue();
        }

        var history = change == "another-booking" ? other.History : scenario.History;
        var clock = change == "clock-before-the-instruction" ? now.AddSeconds(-1) : now;

        // Act
        var deliverable = instruction.CanDeliver(history, scenario.Booking.TotalPrice, scenario.Booking.Status, account, clock);

        // Assert
        deliverableBefore.ShouldBeTrue();
        deliverable.ShouldBeFalse();
    }
}
