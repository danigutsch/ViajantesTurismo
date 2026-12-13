using System.Text.Json;
using SharedKernel.BuildingBlocks;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Infrastructure.Payments;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Payments;

/// <summary>Protects payments that follow the currency of the tour.</summary>
public sealed class TourCurrencyPaymentTests
{
    [Theory]
    [InlineData("BRL")]
    [InlineData("EUR")]
    [InlineData("USD")]
    public void A_booking_is_paid_in_the_tours_currency_without_a_quote(string currency)
    {
        // Arrange
        var scenario = new PaymentScenario(Currency.Restore(currency));
        var installment = scenario.ApproveSchedule();
        var receipt = scenario.RecordReceipt(100m, 0m, installment);

        // Act
        _ = FinancialHistoryTestData.Reconcile(scenario, receipt, 100m, null, FinancialHistoryTestData.Select(installment.Id, 100m));

        // Assert
        scenario.Booking.AmountPaid.ShouldBe(100m);
        scenario.Booking.RemainingBalance.ShouldBe(0m);
    }

    [Fact]
    public void A_receipt_in_another_currency_needs_an_approved_quote_into_that_currency()
    {
        // Arrange
        var scenario = new PaymentScenario(Currency.Brl);
        var installment = scenario.ApproveSchedule();
        var euro = FinancialHistoryTestData.ApproveQuote(scenario, Currency.Eur, 0.2m, false);
        var dollar = FinancialHistoryTestData.ApproveQuote(scenario, Currency.Usd, 0.2m, false);
        var receipt = FinancialHistoryTestData.RecordReceipt(scenario, Currency.Eur, 20m, installment, 100m);
        var allocation = FinancialHistoryTestData.Select(installment.Id, 100m);

        // Act
        var withoutQuote = scenario.Tour.DraftBookingReceiptReconciliation(scenario.Booking.Id, scenario.History.Version, receipt, 100m, null, [allocation], "owner", PaymentScenario.Now);
        var otherCurrency = scenario.Tour.DraftBookingReceiptReconciliation(scenario.Booking.Id, scenario.History.Version, receipt, 100m, dollar, [allocation], "owner", PaymentScenario.Now);
        _ = FinancialHistoryTestData.Reconcile(scenario, receipt, 100m, euro, allocation);

        // Assert
        withoutQuote.Status.ShouldBe(ResultStatus.Invalid);
        otherCurrency.Status.ShouldBe(ResultStatus.Invalid);
        scenario.Booking.AmountPaid.ShouldBe(100m);
    }

    [Fact]
    public void A_quote_into_the_tours_own_currency_is_refused()
    {
        // Arrange
        var scenario = new PaymentScenario(Currency.Usd);
        _ = scenario.ApproveSchedule();

        // Act
        var result = FinancialHistoryTestData.DraftQuote(scenario, FinancialHistoryTestData.Terms(Currency.Usd, 1m), false);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["settlementCurrency"]);
    }

    [Fact]
    public void An_instruction_freezes_both_the_tours_currency_and_the_recipients_currency()
    {
        // Arrange
        var scenario = new PaymentScenario(Currency.Usd);
        var installment = scenario.ApproveSchedule();
        var euro = FinancialHistoryTestData.ApproveQuote(scenario, Currency.Eur, 0.9m, false);
        var real = FinancialHistoryTestData.ApproveQuote(scenario, Currency.Brl, 5m, false);

        // Act
        var iban = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, FinancialHistoryTestData.VerifiedEuroAccount(), [installment.Id], euro, "reference", PaymentScenario.Now);
        var pix = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, FinancialHistoryTestData.VerifiedPixAccount(), [installment.Id], real, "reference", PaymentScenario.Now);
        var withoutQuote = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, FinancialHistoryTestData.VerifiedEuroAccount(), [installment.Id], null, "reference", PaymentScenario.Now);
        var otherQuote = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, FinancialHistoryTestData.VerifiedEuroAccount(), [installment.Id], real, "reference", PaymentScenario.Now);

        // Assert
        iban.Value.ObligationCurrency.ShouldBe(Currency.Usd);
        iban.Value.ObligationAmount.ShouldBe(100m);
        iban.Value.SettlementCurrency.ShouldBe(Currency.Eur);
        iban.Value.SettlementAmount.ShouldBe(90m);
        pix.Value.SettlementCurrency.ShouldBe(Currency.Brl);
        pix.Value.SettlementAmount.ShouldBe(500m);
        FrozenPaymentInstruction.Restore(iban.Value.ExportState()).IsSuccess.ShouldBeTrue();
        withoutQuote.IsFailure.ShouldBeTrue();
        otherQuote.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void A_refund_of_a_receipt_in_another_currency_needs_a_refund_quote_into_that_currency()
    {
        // Arrange
        var now = PaymentScenario.Now;
        var scenario = new PaymentScenario(Currency.Usd);
        var installment = scenario.ApproveSchedule();
        var paid = FinancialHistoryTestData.ApproveQuote(scenario, Currency.Eur, 0.5m, false);
        var receipt = FinancialHistoryTestData.RecordReceipt(scenario, Currency.Eur, 50m, installment, 100m);
        _ = FinancialHistoryTestData.Reconcile(scenario, receipt, 100m, paid);
        var real = FinancialHistoryTestData.ApproveQuote(scenario, Currency.Brl, 0.5m, true);
        var euro = FinancialHistoryTestData.ApproveQuote(scenario, Currency.Eur, 0.5m, true);

        // Act
        var otherQuote = scenario.Tour.DraftBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, receipt, 50m, 100m, 100m, real, [], "refund", now, "owner", now, 50m);
        var refund = scenario.Tour.DraftBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, receipt, 50m, 100m, 100m, euro, [], "refund", now, "owner", now, 50m);

        // Assert
        otherQuote.IsFailure.ShouldBeTrue();
        refund.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void A_stored_history_keeps_its_currency_and_rejects_an_unsupported_one()
    {
        // Arrange
        var scenario = new PaymentScenario(Currency.Usd);
        var installment = scenario.ApproveSchedule();
        _ = FinancialHistoryTestData.ApproveQuote(scenario, Currency.Eur, 0.9m, false);
        _ = scenario.RecordReceipt(100m, 0m, installment);
        var json = JsonSerializer.Serialize(scenario.History.ExportState(), PaymentPersistenceJsonContext.Default.BookingFinancialState);
        var state = JsonSerializer.Deserialize(json, PaymentPersistenceJsonContext.Default.BookingFinancialState).ShouldNotBeNull();

        // Act
        var restored = BookingFinancialHistory.Restore(state);
        var unsupported = BookingFinancialHistory.Restore(state with
        {
            Currency = Currency.Create("JPY").Value
        });
        var quotedIntoItself = BookingFinancialHistory.Restore(state with
        {
            Currency = Currency.Eur
        });

        // Assert
        restored.Value.Currency.ShouldBe(Currency.Usd);
        unsupported.IsFailure.ShouldBeTrue();
        quotedIntoItself.IsFailure.ShouldBeTrue();
    }
}
