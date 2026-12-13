using SharedKernel.BuildingBlocks;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Domain.Shared;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Payments;

/// <summary>Protects the Tour-level guards in front of every booking financial change.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class TourBookingPaymentGuardTests
{
    [Fact]
    public void A_receipt_with_an_undefined_payment_method_is_rejected_before_any_history_exists()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var settlement = ReceiptSettlement.Create(Currency.Eur, 100m, 0m).Value;

        // Act
        var result = scenario.Tour.RecordBookingReceipt(scenario.Booking.Id, 0, settlement, FinancialHistoryTestData.BusinessDate, null,
            (PaymentMethod)999, "receipt", [], "owner", PaymentScenario.Now, FinancialHistoryTestData.BusinessDate);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["method"]);
        scenario.Booking.HasFinancialHistory.ShouldBeFalse();
    }

    [Fact]
    public void Bookings_of_a_tour_not_priced_in_euro_cannot_start_a_financial_history()
    {
        // Arrange
        var tour = EntityBuilders.BuildTour(new TourOptions(Pricing: new TourPricingOptions(Currency: Currency.Brl)));
        var booking = BookingTestHelpers.AddSingleCustomerBooking(tour).Value;
        var installment = PaymentInstallment.Create(100m, PaymentScenario.DueDate).Value;

        // Act
        var result = tour.DraftBookingPaymentSchedule(booking.Id, 0, 100m, [installment], "owner", PaymentScenario.Now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["obligationCurrency"]);
        booking.HasFinancialHistory.ShouldBeFalse();
    }

    [Fact]
    public void A_financial_change_for_a_booking_the_tour_does_not_hold_is_not_found()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = PaymentInstallment.Create(100m, PaymentScenario.DueDate).Value;

        // Act
        var result = scenario.Tour.DraftBookingPaymentSchedule(Guid.CreateVersion7(), 0, 100m, [installment], "owner", PaymentScenario.Now);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        scenario.Booking.HasFinancialHistory.ShouldBeFalse();
    }

    [Fact]
    public void A_rejected_first_financial_change_does_not_leave_an_empty_history_on_the_booking()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var terms = AgreedFxQuote.Create(5m, "bank", "agreement", PaymentScenario.Now, PaymentScenario.Now.AddHours(1), PaymentScenario.Now).Value;

        // Act
        var result = scenario.Tour.DraftBookingPaymentQuote(scenario.Booking.Id, 7, terms, false, "owner", PaymentScenario.Now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Booking.HasFinancialHistory.ShouldBeFalse();
        scenario.Booking.CanBeRemoved.ShouldBeTrue();
    }

    [Theory]
    [InlineData("unknown-booking")]
    [InlineData("booking-without-financial-history")]
    public void An_instruction_cannot_be_generated_for_a_booking_without_financial_history(string missing)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var booking = missing == "unknown-booking" ? Guid.CreateVersion7() : scenario.Booking.Id;
        var account = FinancialHistoryTestData.VerifiedEuroAccount();

        // Act
        var result = scenario.Tour.CreateBookingPaymentInstruction(booking, account, [Guid.CreateVersion7()], null, "reference", PaymentScenario.Now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public void An_instruction_frozen_for_another_tours_booking_is_neither_deliverable_nor_reproducible()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var account = FinancialHistoryTestData.VerifiedEuroAccount();
        var instruction = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, account, [installment.Id], null, "reference", PaymentScenario.Now).Value;
        var otherTour = new PaymentScenario().Tour;

        // Act
        var deliverable = otherTour.CanDeliverBookingPaymentInstruction(instruction, account, PaymentScenario.Now);
        var regenerated = otherTour.CreateBookingPaymentInstruction(scenario.Booking.Id, account, [installment.Id], null, "reference", PaymentScenario.Now);

        // Assert
        deliverable.ShouldBeFalse();
        regenerated.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Tour.CanDeliverBookingPaymentInstruction(instruction, account, PaymentScenario.Now).ShouldBeTrue();
    }

    [Fact]
    public void Loaded_financial_history_attaches_to_its_booking_and_restores_the_balance()
    {
        // Arrange
        var scenario = new PaymentScenario();
        scenario.ApproveSchedule();
        var history = BookingFinancialHistory.Restore(scenario.History.ExportState()).Value;
        var reloaded = EntityBuilders.BuildTour(new TourOptions(Pricing: new TourPricingOptions(BasePrice: 99m, RegularBikePrice: 1m, Currency: Currency.Eur)));
        var booking = reloaded.AddBooking(scenario.Booking.Id, TourBookingRequest.CreateSingle(Guid.CreateVersion7(), BikeType.Regular, RoomType.DoubleOccupancy),
            PaymentScenario.Now.UtcDateTime).Value;

        // Act
        history.AttachTo(booking);

        // Assert
        booking.FinancialHistory.ShouldBeSameAs(history);
        booking.RemainingBalance.ShouldBe(100m);
        booking.CanBeRemoved.ShouldBeFalse();
    }

    [Fact]
    public void Financial_history_cannot_be_attached_to_another_booking()
    {
        // Arrange
        var scenario = new PaymentScenario();
        scenario.ApproveSchedule();
        var history = scenario.History;
        var other = new PaymentScenario();

        // Act
        var attach = () => history.AttachTo(other.Booking);

        // Assert
        attach.ShouldThrow<InvalidOperationException>();
        other.Booking.HasFinancialHistory.ShouldBeFalse();
    }

    [Fact]
    public void An_older_financial_history_cannot_replace_the_attached_one()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var older = BookingFinancialHistory.Restore(scenario.History.ExportState()).Value;
        scenario.RecordReceipt(50m, 0m, installment);
        var current = scenario.History;

        // Act
        var attach = () => older.AttachTo(scenario.Booking);

        // Assert
        attach.ShouldThrow<InvalidOperationException>();
        scenario.Booking.FinancialHistory.ShouldBeSameAs(current);
    }
}
