using SharedKernel.BuildingBlocks;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Payments;

/// <summary>Protects the fail-closed validation of stored booking financial history.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.PersistenceCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class FinancialStoredHistoryRuleTests
{
    [Theory]
    [InlineData("missing-state")]
    [InlineData("superseded-draft-terms")]
    [InlineData("terms-created-after-the-last-change")]
    [InlineData("terms-approved-before-they-were-drafted")]
    [InlineData("terms-self-approved-while-two-staff-were-active")]
    [InlineData("terms-approved-with-no-active-staff")]
    [InlineData("terms-approved-without-a-staff-count")]
    [InlineData("quote-approved-without-a-staff-count")]
    [InlineData("two-current-terms")]
    [InlineData("installment-shared-between-terms")]
    [InlineData("installment-of-nothing")]
    [InlineData("quote-self-approved-while-two-staff-were-active")]
    [InlineData("quote-approved-before-it-was-drafted")]
    [InlineData("receipt-recorded-at-a-local-instant")]
    [InlineData("receipt-recorded-after-the-last-change")]
    [InlineData("receipt-without-a-recorder")]
    [InlineData("receipt-with-an-undefined-method")]
    [InlineData("receipt-settled-at-a-local-instant")]
    [InlineData("receipt-without-proposals")]
    [InlineData("receipt-proposing-nothing")]
    [InlineData("receipt-proposing-an-installment-twice")]
    [InlineData("reconciliation-with-sub-cent-credit")]
    [InlineData("reconciliation-without-a-creator")]
    [InlineData("real-receipt-reconciled-without-a-quote")]
    [InlineData("reconciliation-approved-before-it-was-drafted")]
    [InlineData("reconciliation-approved-for-another-reason")]
    [InlineData("reconciliation-self-approved-while-two-staff-were-active")]
    [InlineData("allocation-of-nothing")]
    [InlineData("allocation-without-a-creator")]
    [InlineData("allocation-from-a-pending-receipt")]
    [InlineData("release-of-nothing")]
    [InlineData("release-of-a-sub-cent-amount")]
    [InlineData("release-approved-before-the-allocation")]
    [InlineData("release-approved-for-another-reason")]
    [InlineData("euro-refund-paying-more-than-its-basis")]
    [InlineData("euro-refund-settled-for-more-than-its-basis")]
    [InlineData("refund-without-a-reference")]
    [InlineData("refund-performed-before-the-receipt-settled")]
    [InlineData("refund-reversing-more-allocation-than-credit")]
    [InlineData("refund-approved-for-another-reason")]
    [InlineData("correction-approved-before-the-refund")]
    [InlineData("correction-approved-for-another-reason")]
    [InlineData("reversal-without-its-allocations")]
    [InlineData("reversal-approved-for-another-reason")]
    [InlineData("reversal-approved-before-the-receipt")]
    [InlineData("withdrawal-approved-for-another-reason")]
    [InlineData("withdrawal-approved-before-the-approval")]
    [InlineData("review-at-a-local-instant")]
    [InlineData("review-after-the-last-change")]
    [InlineData("review-without-a-reviewer")]
    [InlineData("refunds-above-the-received-cash")]
    [InlineData("refund-reversing-more-credit-than-approved")]
    [InlineData("allocations-above-the-approved-credit")]
    [InlineData("installment-paid-beyond-its-amount")]
    public void Stored_history_that_breaks_a_financial_invariant_is_rejected_as_a_whole(string corruption)
    {
        // Arrange
        var state = PaymentStoredStateScenario.Create();
        var later = state.LastChangedAt.AddHours(1);
        var local = PaymentScenario.Now.ToOffset(TimeSpan.FromHours(1));
        var terms = state.Schedules[0];
        var termsApproval = terms.Approval.ShouldNotBeNull();
        var quote = state.Quotes[0];
        var quoteApproval = quote.Approval.ShouldNotBeNull();
        var receipt = state.Receipts[0];
        var reversedReceipt = state.Receipts[1];
        var reconciliation = state.Reconciliations[0];
        var reconciliationApproval = reconciliation.Approval.ShouldNotBeNull();
        var allocation = state.Allocations[0];
        var release = state.Releases[0];
        var refund = state.Refunds[0];
        var refundApproval = refund.Approval.ShouldNotBeNull();
        var correction = state.RefundCorrections[0];
        var reversal = state.Reversals[0];
        var withdrawal = state.Withdrawals[0];
        var review = state.Reviews[0];
        var corrupt = corruption switch
        {
            "missing-state" => null,
            "superseded-draft-terms" => state with { Schedules = [terms with { Approval = null, Superseded = true }] },
            "terms-created-after-the-last-change" => state with { Schedules = [terms with { CreatedAt = later, Approval = termsApproval with { ApprovedAt = later } }] },
            "terms-approved-before-they-were-drafted" => state with { Schedules = [terms with { Approval = termsApproval with { ApprovedAt = terms.CreatedAt.AddSeconds(-1) } }] },
            "terms-self-approved-while-two-staff-were-active" => state with { Schedules = [terms with { Approval = termsApproval with { ActiveStaffCount = 2 } }] },
            "terms-approved-with-no-active-staff" => state with { Schedules = [terms with { Approval = termsApproval with { ActiveStaffCount = 0 } }] },
            "terms-approved-without-a-staff-count" => state with { Schedules = [terms with { Approval = termsApproval with { ActiveStaffCount = null } }] },
            "quote-approved-without-a-staff-count" => state with { Quotes = [quote with { Approval = quoteApproval with { ActiveStaffCount = null } }] },
            "two-current-terms" => state with { Schedules = [terms, terms with { Id = Guid.CreateVersion7(), Number = 2, Installments = [terms.Installments[0] with { Id = Guid.CreateVersion7() }] }] },
            "installment-shared-between-terms" => state with { Schedules = [terms with { Superseded = true }, terms with { Id = Guid.CreateVersion7(), Number = 2 }] },
            "installment-of-nothing" => state with { Schedules = [terms with { Installments = [terms.Installments[0] with { Amount = 0m }] }] },
            "quote-self-approved-while-two-staff-were-active" => state with { Quotes = [quote with { Approval = quoteApproval with { ActiveStaffCount = 2 } }] },
            "quote-approved-before-it-was-drafted" => state with { Quotes = [quote with { Approval = quoteApproval with { ApprovedAt = quote.CreatedAt.AddSeconds(-1) } }] },
            "receipt-recorded-at-a-local-instant" => state with { Receipts = [receipt with { CreatedAt = local }, reversedReceipt] },
            "receipt-recorded-after-the-last-change" => state with { Receipts = [receipt with { CreatedAt = later }, reversedReceipt] },
            "receipt-without-a-recorder" => state with { Receipts = [receipt with { CreatedBy = " " }, reversedReceipt] },
            "receipt-with-an-undefined-method" => state with { Receipts = [receipt with { Method = (PaymentMethod)999 }, reversedReceipt] },
            "receipt-settled-at-a-local-instant" => state with { Receipts = [receipt with { SettledAt = local }, reversedReceipt] },
            "receipt-without-proposals" => state with { Receipts = [receipt with { ProposedAllocations = default }, reversedReceipt] },
            "receipt-proposing-nothing" => state with { Receipts = [receipt with { ProposedAllocations = [receipt.ProposedAllocations[0] with { EuroAmount = 0m }] }, reversedReceipt] },
            "receipt-proposing-an-installment-twice" => state with { Receipts = [receipt with { ProposedAllocations = [receipt.ProposedAllocations[0], receipt.ProposedAllocations[0]] }, reversedReceipt] },
            "reconciliation-with-sub-cent-credit" => state with { Reconciliations = [reconciliation with { EuroCredit = 120.001m }] },
            "reconciliation-without-a-creator" => state with { Reconciliations = [reconciliation with { CreatedBy = " " }] },
            "real-receipt-reconciled-without-a-quote" => state with { Receipts = [receipt with { Currency = Currency.Brl }, reversedReceipt] },
            "reconciliation-approved-before-it-was-drafted" => state with { Reconciliations = [reconciliation with { Approval = reconciliationApproval with { ApprovedAt = reconciliation.CreatedAt.AddSeconds(-1) } }] },
            "reconciliation-approved-for-another-reason" => state with { Reconciliations = [reconciliation with { Approval = reconciliationApproval with { Reason = FinancialReason.QuoteAgreed } }] },
            "reconciliation-self-approved-while-two-staff-were-active" => state with { Reconciliations = [reconciliation with { Approval = reconciliationApproval with { ActiveStaffCount = 2 } }] },
            "allocation-of-nothing" => state with { Allocations = [allocation with { EuroAmount = 0m }] },
            "allocation-without-a-creator" => state with { Allocations = [allocation with { CreatedBy = " " }] },
            "allocation-from-a-pending-receipt" => state with { Allocations = [allocation with { ReceiptId = reversedReceipt.Id }] },
            "release-of-nothing" => state with { Releases = [release with { EuroAmount = 0m }] },
            "release-of-a-sub-cent-amount" => state with { Releases = [release with { EuroAmount = 0.001m }] },
            "release-approved-before-the-allocation" => state with { Releases = [release with { Approval = release.Approval with { ApprovedAt = allocation.CreatedAt.AddSeconds(-1) } }] },
            "release-approved-for-another-reason" => state with { Releases = [release with { Approval = release.Approval with { Reason = FinancialReason.ReceiptError } }] },
            "euro-refund-paying-more-than-its-basis" => state with { Refunds = [refund with { EuroCashPayable = 21m }] },
            "euro-refund-settled-for-more-than-its-basis" => state with { Refunds = [refund with { ActualSettlement = 21m, FxDifference = 1m }] },
            "refund-without-a-reference" => state with { Refunds = [refund with { Reference = " " }] },
            "refund-performed-before-the-receipt-settled" => state with { Refunds = [refund with { PerformedAt = PaymentScenario.Now.AddSeconds(-1) }] },
            "refund-reversing-more-allocation-than-credit" => state with { Refunds = [refund with { ReversedAllocations = [refund.ReversedAllocations[0] with { EuroAmount = 20.01m }] }] },
            "refund-approved-for-another-reason" => state with { Refunds = [refund with { Approval = refundApproval with { Reason = FinancialReason.ReceiptError } }] },
            "correction-approved-before-the-refund" => state with { RefundCorrections = [correction with { Approval = correction.Approval with { ApprovedAt = refundApproval.ApprovedAt.AddSeconds(-1) } }] },
            "correction-approved-for-another-reason" => state with { RefundCorrections = [correction with { Approval = correction.Approval with { Reason = FinancialReason.RefundPerformed } }] },
            "reversal-without-its-allocations" => state with { Reversals = [reversal with { AllocationIds = default }] },
            "reversal-approved-for-another-reason" => state with { Reversals = [reversal with { Approval = reversal.Approval with { Reason = FinancialReason.RefundRecordError } }] },
            "reversal-approved-before-the-receipt" => state with { Reversals = [reversal with { Approval = reversal.Approval with { ApprovedAt = reversedReceipt.CreatedAt.AddSeconds(-1) } }] },
            "withdrawal-approved-for-another-reason" => state with { Withdrawals = [withdrawal with { Approval = withdrawal.Approval with { Reason = FinancialReason.QuoteAgreed } }] },
            "withdrawal-approved-before-the-approval" => state with { Withdrawals = [withdrawal with { Approval = withdrawal.Approval with { ApprovedAt = quoteApproval.ApprovedAt.AddSeconds(-1) } }] },
            "review-at-a-local-instant" => state with { Reviews = [review with { ReviewedAt = local }] },
            "review-after-the-last-change" => state with { Reviews = [review with { ReviewedAt = later }] },
            "review-without-a-reviewer" => state with { Reviews = [review with { ReviewerId = " " }] },
            "refunds-above-the-received-cash" => state with { RefundCorrections = [], Refunds = [refund with { OriginalCashBasis = 121m, EuroCashPayable = 121m, ActualSettlement = 121m }] },
            "refund-reversing-more-credit-than-approved" => state with { RefundCorrections = [], Reconciliations = [reconciliation with { EuroCredit = 100m }], Refunds = [refund with { OriginalCashBasis = 110m, EuroCashPayable = 110m, ActualSettlement = 110m, EuroCreditReversed = 110m }] },
            "allocations-above-the-approved-credit" => state with { Reconciliations = [reconciliation with { EuroCredit = 60m }], Allocations = [allocation with { EuroAmount = 100m }] },
            "installment-paid-beyond-its-amount" => state with { Allocations = [allocation, allocation with { Id = Guid.CreateVersion7(), EuroAmount = 60m }] },
            _ => throw new ArgumentOutOfRangeException(nameof(corruption))
        };

        // Act
        var restored = BookingFinancialHistory.Restore(corrupt);

        // Assert
        restored.Status.ShouldBe(ResultStatus.Invalid);
        restored.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["storedFinancialHistory"]);
    }

    [Fact]
    public void Stored_credit_totals_that_cannot_be_represented_are_rejected_instead_of_overflowing()
    {
        // Arrange
        var state = PaymentStoredStateScenario.Create();
        var reconciliation = state.Reconciliations[0];
        var corrupt = state with
        {
            Reconciliations = [reconciliation with { EuroCredit = decimal.MaxValue }, reconciliation with { Id = Guid.CreateVersion7(), EuroCredit = decimal.MaxValue }]
        };

        // Act
        var restored = BookingFinancialHistory.Restore(corrupt);

        // Assert
        restored.Status.ShouldBe(ResultStatus.Invalid);
        restored.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["storedFinancialTotals"]);
    }

    [Fact]
    public void Stored_reviews_of_terms_quotes_and_reconciliations_and_a_withdrawal_of_terms_restore_with_the_same_standing()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var terms = scenario.History.ExportState().Schedules[0].Id;
        var quote = FinancialHistoryTestData.ApproveQuote(scenario, 5m, false);
        var receipt = scenario.RecordReceipt(100m, 0m, installment);
        var reconciliation = FinancialHistoryTestData.Reconcile(scenario, receipt, 100m, null, FinancialHistoryTestData.Select(installment.Id, 100m));
        scenario.Tour.ReviewBookingFinancialRecord(scenario.Booking.Id, scenario.History.Version, terms, false, "reviewer", PaymentScenario.Now).IsSuccess.ShouldBeTrue();
        scenario.Tour.ReviewBookingFinancialRecord(scenario.Booking.Id, scenario.History.Version, quote, true, "reviewer", PaymentScenario.Now).IsSuccess.ShouldBeTrue();
        scenario.Tour.ReviewBookingFinancialRecord(scenario.Booking.Id, scenario.History.Version, reconciliation, false, "reviewer", PaymentScenario.Now).IsSuccess.ShouldBeTrue();
        scenario.Tour.WithdrawBookingFinancialApproval(scenario.Booking.Id, scenario.History.Version, terms,
            FinancialHistoryTestData.Approval(FinancialReason.ApprovalWithdrawn)).IsSuccess.ShouldBeTrue();

        // Act
        var restored = BookingFinancialHistory.Restore(scenario.History.ExportState());

        // Assert
        restored.IsSuccess.ShouldBeTrue();
        restored.Value.Version.ShouldBe(scenario.History.Version);
        restored.Value.ExportState().Reviews.Length.ShouldBe(3);
        restored.Value.IsApprovalWithdrawn(terms).ShouldBeTrue();
        restored.Value.TermsAreStale(100m).ShouldBeTrue();
        restored.Value.OutstandingEuro.ShouldBe(0m);
        restored.Value.GetDomainEvents().ShouldBeEmpty();
    }

    [Fact]
    public void A_stored_real_refund_restores_only_with_its_own_refund_quote_and_the_cash_that_quote_settles()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var now = PaymentScenario.Now;
        var paymentQuote = FinancialHistoryTestData.ApproveQuote(scenario, 5m, false);
        var refundQuote = FinancialHistoryTestData.ApproveQuote(scenario, 6m, true);
        var receipt = FinancialHistoryTestData.RecordBrlReceipt(scenario, 500m, installment, 100m);
        FinancialHistoryTestData.Reconcile(scenario, receipt, 100m, paymentQuote, FinancialHistoryTestData.Select(installment.Id, 100m));
        var allocation = scenario.History.ExportState().Allocations.ShouldHaveSingleItem().Id;
        var refund = scenario.Tour.DraftBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, receipt, 500m, 100m, 100m, refundQuote,
            [FinancialHistoryTestData.Select(allocation, 100m)], "refund", now, "owner", now, 600m).Value;
        scenario.Tour.ApproveBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, refund,
            FinancialHistoryTestData.Approval(FinancialReason.RefundPerformed), TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        var state = scenario.History.ExportState();
        var stored = state.Refunds.ShouldHaveSingleItem();

        // Act
        var intact = BookingFinancialHistory.Restore(state);
        var paymentQuoteUsed = BookingFinancialHistory.Restore(state with
        {
            Refunds = [stored with { QuoteId = paymentQuote }]
        });
        var quoteMissing = BookingFinancialHistory.Restore(state with
        {
            Refunds = [stored with { QuoteId = null }]
        });
        var otherCash = BookingFinancialHistory.Restore(state with
        {
            Refunds = [stored with { ActualSettlement = 590m, FxDifference = 90m }]
        });

        // Assert
        intact.IsSuccess.ShouldBeTrue();
        intact.Value.GetReceiptRefundableCash(receipt).ShouldBe(0m);
        paymentQuoteUsed.Status.ShouldBe(ResultStatus.Invalid);
        quoteMissing.Status.ShouldBe(ResultStatus.Invalid);
        otherCash.Status.ShouldBe(ResultStatus.Invalid);
    }
}
