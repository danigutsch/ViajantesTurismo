using SharedKernel.BuildingBlocks;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Payments;

/// <summary>Protects the fail-closed validation of stored frozen payment instruction terms.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.PersistenceCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class PaymentInstructionStoredTermsTests
{
    [Theory]
    [InlineData("missing-terms", "storedInstruction")]
    [InlineData("no-booking", "storedInstruction")]
    [InlineData("no-terms-revision", "storedInstruction")]
    [InlineData("no-account", "storedInstruction")]
    [InlineData("no-account-revision", "storedInstruction")]
    [InlineData("unsupported-currency", "storedInstruction")]
    [InlineData("unsupported-tour-currency", "storedInstruction")]
    [InlineData("missing-creation-instant", "storedInstruction")]
    [InlineData("local-creation-instant", "storedInstruction")]
    [InlineData("blank-reference", "storedInstruction")]
    [InlineData("overlong-reference", "storedInstruction")]
    [InlineData("control-character-reference", "storedInstruction")]
    [InlineData("installments-missing", "storedInstruction")]
    [InlineData("no-installments", "storedInstruction")]
    [InlineData("missing-installment", "storedInstruction")]
    [InlineData("installment-without-id", "storedInstruction")]
    [InlineData("installment-of-nothing", "storedInstruction")]
    [InlineData("sub-cent-installment", "storedInstruction")]
    [InlineData("installment-without-due-date", "storedInstruction")]
    [InlineData("negative-installment-settlement", "storedInstruction")]
    [InlineData("sub-cent-installment-settlement", "storedInstruction")]
    [InlineData("installment-frozen-twice", "storedInstruction")]
    [InlineData("obligation-total-differs-from-installments", "storedInstruction")]
    [InlineData("settlement-total-differs-from-installments", "storedInstruction")]
    [InlineData("quote-identifier-without-an-exchange", "storedInstruction")]
    [InlineData("installments-out-of-due-order", "storedInstructionInstallments")]
    [InlineData("misreported-rounding-adjustment", "storedInstructionInstallments")]
    [InlineData("totals-that-cannot-be-represented", "storedInstructionTotals")]
    public void Stored_euro_instruction_terms_that_are_incomplete_or_inconsistent_fail_to_restore(string corruption, string expectedField)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installments = FinancialHistoryTestData.ApproveSchedule(scenario, 60m, 40m);
        var terms = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, FinancialHistoryTestData.VerifiedEuroAccount(),
            [installments[0].Id, installments[1].Id], null, "reference", PaymentScenario.Now).Value.ExportState();
        var first = terms.Installments[0];
        var second = terms.Installments[1];
        var corrupt = corruption switch
        {
            "missing-terms" => null,
            "no-booking" => terms with { BookingId = Guid.Empty },
            "no-terms-revision" => terms with { ScheduleId = Guid.Empty },
            "no-account" => terms with { AccountId = Guid.Empty },
            "no-account-revision" => terms with { AccountRevisionId = Guid.Empty },
            "unsupported-currency" => terms with { SettlementCurrency = Currency.Create("JPY").Value },
            "unsupported-tour-currency" => terms with { ObligationCurrency = Currency.Create("JPY").Value },
            "missing-creation-instant" => terms with { CreatedAt = default },
            "local-creation-instant" => terms with { CreatedAt = PaymentScenario.Now.ToOffset(TimeSpan.FromHours(1)) },
            "blank-reference" => terms with { Reference = " " },
            "overlong-reference" => terms with { Reference = new string('r', 129) },
            "control-character-reference" => terms with { Reference = "reference\n" },
            "installments-missing" => terms with { Installments = default },
            "no-installments" => terms with { Installments = [] },
            "missing-installment" => terms with { Installments = [null!, second] },
            "installment-without-id" => terms with { Installments = [first with { InstallmentId = Guid.Empty }, second] },
            "installment-of-nothing" => terms with { Installments = [first with { ObligationAmount = 0m }, second] },
            "sub-cent-installment" => terms with { Installments = [first with { ObligationAmount = 60.001m }, second] },
            "installment-without-due-date" => terms with { Installments = [first with { DueDate = default }, second] },
            "negative-installment-settlement" => terms with { Installments = [first with { SettlementAmount = -60m }, second] },
            "sub-cent-installment-settlement" => terms with { Installments = [first with { SettlementAmount = 60.001m }, second] },
            "installment-frozen-twice" => terms with { Installments = [first, second with { InstallmentId = first.InstallmentId }] },
            "obligation-total-differs-from-installments" => terms with { ObligationAmount = 99m },
            "settlement-total-differs-from-installments" => terms with { SettlementAmount = 99m },
            "quote-identifier-without-an-exchange" => terms with { QuoteId = Guid.CreateVersion7() },
            "installments-out-of-due-order" => terms with { Installments = [first with { DueDate = second.DueDate }, second with { DueDate = first.DueDate }] },
            "misreported-rounding-adjustment" => terms with { Installments = [first with { RoundingAdjustment = 0.01m }, second] },
            "totals-that-cannot-be-represented" => terms with { Installments = [first with { ObligationAmount = decimal.MaxValue }, second with { ObligationAmount = decimal.MaxValue }] },
            _ => throw new ArgumentOutOfRangeException(nameof(corruption))
        };

        // Act
        var restored = FrozenPaymentInstruction.Restore(corrupt);

        // Assert
        restored.Status.ShouldBe(ResultStatus.Invalid);
        restored.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([expectedField]);
    }

    [Theory]
    [InlineData("quote-missing", "storedInstruction")]
    [InlineData("quote-never-approved", "storedInstruction")]
    [InlineData("refund-quote", "storedInstruction")]
    [InlineData("quote-into-another-currency", "storedInstruction")]
    [InlineData("another-quote-identifier", "storedInstruction")]
    [InlineData("quote-with-an-invalid-rate", "storedQuote")]
    [InlineData("quote-approved-after-the-instruction", "storedQuote")]
    [InlineData("instruction-created-after-the-quote-expired", "storedQuote")]
    [InlineData("settlement-not-at-the-quoted-rate", "storedQuote")]
    public void Stored_real_instruction_terms_must_carry_the_approved_payment_quote_that_produced_their_settlement(string corruption, string expectedField)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var quoteId = FinancialHistoryTestData.ApproveQuote(scenario, 5m, false);
        var terms = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, FinancialHistoryTestData.VerifiedPixAccount(),
            [installment.Id], quoteId, "reference", PaymentScenario.Now).Value.ExportState();
        var quote = terms.Quote.ShouldNotBeNull();
        var approval = quote.Approval.ShouldNotBeNull();
        var frozen = terms.Installments[0];
        var corrupt = corruption switch
        {
            "quote-missing" => terms with { Quote = null },
            "quote-never-approved" => terms with { Quote = quote with { Approval = null } },
            "refund-quote" => terms with { Quote = quote with { ForRefund = true } },
            "quote-into-another-currency" => terms with { Quote = quote with { SettlementCurrency = Currency.Usd } },
            "another-quote-identifier" => terms with { QuoteId = Guid.CreateVersion7() },
            "quote-with-an-invalid-rate" => terms with { Quote = quote with { Rate = -5m } },
            "quote-approved-after-the-instruction" => terms with { Quote = quote with { Approval = approval with { ApprovedAt = terms.CreatedAt.AddSeconds(1) } } },
            "instruction-created-after-the-quote-expired" => terms with { CreatedAt = quote.ExpiresAt },
            "settlement-not-at-the-quoted-rate" => terms with { SettlementAmount = 501m, Installments = [frozen with { SettlementAmount = 501m }] },
            _ => throw new ArgumentOutOfRangeException(nameof(corruption))
        };

        // Act
        var restored = FrozenPaymentInstruction.Restore(corrupt);

        // Assert
        restored.Status.ShouldBe(ResultStatus.Invalid);
        restored.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([expectedField]);
        FrozenPaymentInstruction.Restore(terms).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Stored_euro_terms_cannot_carry_a_quote_or_a_settlement_other_than_the_euro_amount()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var quoteId = FinancialHistoryTestData.ApproveQuote(scenario, 5m, false);
        var euro = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, FinancialHistoryTestData.VerifiedEuroAccount(),
            [installment.Id], null, "reference", PaymentScenario.Now).Value.ExportState();
        var real = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, FinancialHistoryTestData.VerifiedPixAccount(),
            [installment.Id], quoteId, "reference", PaymentScenario.Now).Value.ExportState();

        // Act
        var withQuote = FrozenPaymentInstruction.Restore(euro with
        {
            Quote = real.Quote
        });
        var otherSettlement = FrozenPaymentInstruction.Restore(real with
        {
            SettlementCurrency = Currency.Eur,
            Quote = null,
            QuoteId = null
        });

        // Assert
        withQuote.Status.ShouldBe(ResultStatus.Invalid);
        withQuote.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["storedInstruction"]);
        otherSettlement.Status.ShouldBe(ResultStatus.Invalid);
        otherSettlement.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["storedInstruction"]);
    }
}
