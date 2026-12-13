using SharedKernel.BuildingBlocks;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Payments;

/// <summary>Protects the rules for recording receipts, reconciling them into EUR credit and reversing them.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class FinancialReceiptRuleTests
{
    [Theory]
    [InlineData("missing-payment-date")]
    [InlineData("payment-date-after-business-date")]
    [InlineData("local-settlement-instant")]
    [InlineData("settlement-after-recording")]
    [InlineData("blank-reference")]
    [InlineData("padded-reference")]
    [InlineData("overlong-reference")]
    [InlineData("control-character-reference")]
    [InlineData("duplicate-installment")]
    [InlineData("missing-selection")]
    [InlineData("installment-outside-the-terms")]
    public void A_receipt_needs_a_past_payment_date_evidenced_UTC_settlement_a_clean_reference_and_distinct_installments(string invalid)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var now = PaymentScenario.Now;
        var businessDate = FinancialHistoryTestData.BusinessDate;
        var paymentDate = invalid switch
        {
            "missing-payment-date" => default,
            "payment-date-after-business-date" => businessDate.AddDays(1),
            _ => businessDate
        };
        DateTimeOffset? settledAt = invalid switch
        {
            "local-settlement-instant" => now.ToOffset(TimeSpan.FromHours(1)),
            "settlement-after-recording" => now.AddSeconds(1),
            _ => now
        };
        var reference = invalid switch
        {
            "blank-reference" => " ",
            "padded-reference" => " receipt ",
            "overlong-reference" => new string('r', 129),
            "control-character-reference" => "receipt\n",
            _ => "receipt"
        };
        var selection = FinancialHistoryTestData.Select(installment.Id, 50m);
        IReadOnlyList<InstallmentAllocation> allocations = invalid switch
        {
            "duplicate-installment" => [selection, selection],
            "missing-selection" => [null!],
            "installment-outside-the-terms" => [FinancialHistoryTestData.Select(Guid.CreateVersion7(), 50m)],
            _ => [selection]
        };
        var version = scenario.History.Version;

        // Act
        var result = scenario.Tour.RecordBookingReceipt(scenario.Booking.Id, version, ReceiptSettlement.Create(Currency.Eur, 100m, 0m).Value,
            paymentDate, settledAt, PaymentMethod.BankTransfer, reference, allocations, "owner", now, businessDate);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["receipt"]);
        scenario.History.ExportState().Receipts.ShouldBeEmpty();
        scenario.History.Version.ShouldBe(version);
    }

    [Fact]
    public void A_receipt_recorded_before_any_terms_exist_cannot_propose_installments()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var now = PaymentScenario.Now;
        var settlement = ReceiptSettlement.Create(Currency.Eur, 100m, 0m).Value;

        // Act
        var proposed = scenario.Tour.RecordBookingReceipt(scenario.Booking.Id, 0, settlement, FinancialHistoryTestData.BusinessDate, null,
            PaymentMethod.Cash, "deposit", [FinancialHistoryTestData.Select(Guid.CreateVersion7(), 100m)], "owner", now, FinancialHistoryTestData.BusinessDate);
        var unassigned = scenario.Tour.RecordBookingReceipt(scenario.Booking.Id, 0, settlement, FinancialHistoryTestData.BusinessDate, null,
            PaymentMethod.Cash, "deposit", [], "owner", now, FinancialHistoryTestData.BusinessDate);

        // Assert
        proposed.Status.ShouldBe(ResultStatus.Invalid);
        unassigned.IsSuccess.ShouldBeTrue();
        scenario.History.IsReceiptPending(unassigned.Value).ShouldBeTrue();
        scenario.Booking.AmountPaid.ShouldBe(0m);
    }

    [Fact]
    public void Recording_a_receipt_raises_a_pending_receipt_event_without_financial_payload()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        scenario.History.ClearDomainEvents();

        // Act
        var receipt = scenario.RecordReceipt(100m, 0m, installment);

        // Assert
        var recorded = scenario.History.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<FinancialLifecycleDomainEvent>();
        recorded.Operation.ShouldBe("ReceiptRecordedPending");
        recorded.Reason.ShouldBe(FinancialReason.ReceiptRecorded);
        recorded.TargetId.ShouldBe(receipt);
        recorded.BookingId.ShouldBe(scenario.Booking.Id);
        recorded.ActorId.ShouldBe("owner");
        recorded.SelfApproved.ShouldBeFalse();
        recorded.ActiveStaffCount.ShouldBeNull();
    }

    [Theory]
    [InlineData("unknown-receipt")]
    [InlineData("negative-credit")]
    [InlineData("sub-cent-credit")]
    [InlineData("duplicate-installment")]
    [InlineData("allocation-above-credit")]
    [InlineData("allocation-above-installment-balance")]
    [InlineData("quote-on-a-euro-receipt")]
    public void A_reconciliation_draft_needs_a_known_receipt_exact_credit_and_allocations_within_credit_and_balance(string invalid)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var receipt = scenario.RecordReceipt(150m, 0m, installment);
        var quote = FinancialHistoryTestData.ApproveQuote(scenario, 5m, false);
        var target = invalid == "unknown-receipt" ? Guid.CreateVersion7() : receipt;
        var credit = invalid switch
        {
            "negative-credit" => -1m,
            "sub-cent-credit" => 100.001m,
            "allocation-above-installment-balance" => 150m,
            _ => 100m
        };
        IReadOnlyList<InstallmentAllocation> allocations = invalid switch
        {
            "duplicate-installment" => [FinancialHistoryTestData.Select(installment.Id, 10m), FinancialHistoryTestData.Select(installment.Id, 10m)],
            "allocation-above-credit" => [FinancialHistoryTestData.Select(installment.Id, 100.01m)],
            "allocation-above-installment-balance" => [FinancialHistoryTestData.Select(installment.Id, 100.01m)],
            _ => [FinancialHistoryTestData.Select(installment.Id, 100m)]
        };
        Guid? selectedQuote = invalid == "quote-on-a-euro-receipt" ? quote : null;
        var version = scenario.History.Version;

        // Act
        var result = scenario.Tour.DraftBookingReceiptReconciliation(scenario.Booking.Id, version, target, credit, selectedQuote, allocations, "owner", PaymentScenario.Now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["reconciliation"]);
        scenario.History.ExportState().Reconciliations.ShouldBeEmpty();
        scenario.History.Version.ShouldBe(version);
    }

    [Theory]
    [InlineData("no-quote")]
    [InlineData("draft-quote")]
    [InlineData("refund-quote")]
    [InlineData("unknown-quote")]
    [InlineData("credit-the-quote-cannot-convert")]
    public void A_real_receipt_is_reconciled_only_through_an_approved_payment_quote_that_can_convert_the_credit(string invalid)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var paymentQuote = FinancialHistoryTestData.ApproveQuote(scenario, 5m, false);
        var draftQuote = FinancialHistoryTestData.DraftQuote(scenario, 5m, false);
        var refundQuote = FinancialHistoryTestData.ApproveQuote(scenario, 5m, true);
        var receipt = FinancialHistoryTestData.RecordBrlReceipt(scenario, 500m, installment, 100m);
        Guid? quote = invalid switch
        {
            "no-quote" => null,
            "draft-quote" => draftQuote,
            "refund-quote" => refundQuote,
            "unknown-quote" => Guid.CreateVersion7(),
            _ => paymentQuote
        };
        var credit = invalid == "credit-the-quote-cannot-convert" ? decimal.MaxValue : 100m;
        var version = scenario.History.Version;

        // Act
        var result = scenario.Tour.DraftBookingReceiptReconciliation(scenario.Booking.Id, version, receipt, credit, quote, [], "owner", PaymentScenario.Now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["reconciliation"]);
        scenario.History.IsReceiptPending(receipt).ShouldBeTrue();
        scenario.History.Version.ShouldBe(version);
    }

    [Fact]
    public void A_real_receipt_reconciled_at_the_agreed_rate_credits_euro_and_reports_the_settlement_difference()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var quote = FinancialHistoryTestData.ApproveQuote(scenario, 5m, false);
        var receipt = FinancialHistoryTestData.RecordBrlReceipt(scenario, 520m, installment, 100m);

        // Act
        var reconciliation = FinancialHistoryTestData.Reconcile(scenario, receipt, 100m, quote, FinancialHistoryTestData.Select(installment.Id, 100m));

        // Assert
        scenario.History.GetReceiptApprovedCredit(receipt).ShouldBe(100m);
        scenario.History.GetReceiptSettlementDifference(receipt).ShouldBe(20m);
        scenario.History.UnallocatedCashCredit(receipt).ShouldBe(20m);
        scenario.History.GetReconciliationSettlementInstant(reconciliation).ShouldBe(PaymentScenario.Now);
        scenario.History.GetReconciliationInstructionId(reconciliation).ShouldBeNull();
        scenario.Booking.RemainingBalance.ShouldBe(0m);
        BookingFinancialHistory.Restore(scenario.History.ExportState()).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void A_later_credit_tranche_must_keep_the_conversion_basis_of_the_first_reconciliation()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var first = FinancialHistoryTestData.ApproveQuote(scenario, 5m, false);
        var other = FinancialHistoryTestData.ApproveQuote(scenario, 4m, false);
        var receipt = FinancialHistoryTestData.RecordBrlReceipt(scenario, 500m, installment, 100m);
        FinancialHistoryTestData.Reconcile(scenario, receipt, 50m, first, FinancialHistoryTestData.Select(installment.Id, 50m));
        var version = scenario.History.Version;

        // Act
        var result = scenario.Tour.DraftBookingReceiptReconciliation(scenario.Booking.Id, version, receipt, 50m, other,
            [FinancialHistoryTestData.Select(installment.Id, 50m)], "owner", PaymentScenario.Now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["reconciliation"]);
        scenario.History.GetReceiptApprovedCredit(receipt).ShouldBe(50m);
    }

    [Fact]
    public void A_later_credit_tranche_cannot_exceed_the_cash_remaining_on_the_receipt()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var receipt = scenario.RecordReceipt(100m, 0m, installment);
        FinancialHistoryTestData.Reconcile(scenario, receipt, 60m, null, FinancialHistoryTestData.Select(installment.Id, 60m));
        var version = scenario.History.Version;

        // Act
        var excessive = scenario.Tour.DraftBookingReceiptReconciliation(scenario.Booking.Id, version, receipt, 40.01m, null, [], "owner", PaymentScenario.Now);
        var unrepresentable = scenario.Tour.DraftBookingReceiptReconciliation(scenario.Booking.Id, version, receipt, decimal.MaxValue, null, [], "owner", PaymentScenario.Now);

        // Assert
        excessive.Status.ShouldBe(ResultStatus.Invalid);
        excessive.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["remainingCashCredit"]);
        unrepresentable.Status.ShouldBe(ResultStatus.Invalid);
        unrepresentable.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["remainingCashCredit"]);
        scenario.History.GetReceiptApprovedCredit(receipt).ShouldBe(60m);
        scenario.History.Version.ShouldBe(version);
    }

    [Fact]
    public void A_first_credit_cannot_exceed_the_gross_cash_of_the_receipt()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var receipt = scenario.RecordReceipt(100m, 5m, installment);
        var version = scenario.History.Version;

        // Act
        var excessive = scenario.Tour.DraftBookingReceiptReconciliation(scenario.Booking.Id, version, receipt, 100.01m, null, [], "owner", PaymentScenario.Now);
        var gross = scenario.Tour.DraftBookingReceiptReconciliation(scenario.Booking.Id, version, receipt, 100m, null, [], "owner", PaymentScenario.Now);

        // Assert
        excessive.Status.ShouldBe(ResultStatus.Invalid);
        excessive.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["remainingCashCredit"]);
        gross.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void A_withdrawn_quote_can_no_longer_convert_a_receipt()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var quote = FinancialHistoryTestData.ApproveQuote(scenario, 5m, false);
        var receipt = FinancialHistoryTestData.RecordBrlReceipt(scenario, 500m, installment, 100m);
        var drafted = FinancialHistoryTestData.DraftReconciliation(scenario, receipt, 100m, quote, FinancialHistoryTestData.Select(installment.Id, 100m));
        scenario.Tour.WithdrawBookingFinancialApproval(scenario.Booking.Id, scenario.History.Version, quote,
            FinancialHistoryTestData.Approval(FinancialReason.ApprovalWithdrawn)).IsSuccess.ShouldBeTrue();

        // Act
        var approval = scenario.Tour.ApproveBookingReceiptReconciliation(scenario.Booking.Id, scenario.History.Version, drafted,
            FinancialHistoryTestData.Approval(FinancialReason.MismatchedReceipt), TestStaffing.SoleAdmin);
        var redraft = scenario.Tour.DraftBookingReceiptReconciliation(scenario.Booking.Id, scenario.History.Version, receipt, 100m, quote,
            [FinancialHistoryTestData.Select(installment.Id, 100m)], "owner", PaymentScenario.Now);

        // Assert
        approval.Status.ShouldBe(ResultStatus.Conflict);
        redraft.Status.ShouldBe(ResultStatus.Invalid);
        redraft.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["remainingCashCredit"]);
        scenario.History.IsReceiptPending(receipt).ShouldBeTrue();
        scenario.Booking.AmountPaid.ShouldBe(0m);
    }

    [Theory]
    [InlineData("unknown-reconciliation")]
    [InlineData("already-approved")]
    [InlineData("superseded-by-a-later-draft")]
    [InlineData("reason-is-not-a-receipt-outcome")]
    [InlineData("exact-receipt-without-frozen-instruction")]
    public void A_reconciliation_is_approved_once_as_the_latest_draft_with_a_receipt_outcome_reason(string rejected)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var receipt = scenario.RecordReceipt(100m, 0m, installment);
        var other = scenario.RecordReceipt(50m, 0m, installment);
        var approved = FinancialHistoryTestData.Reconcile(scenario, other, 10m, null, FinancialHistoryTestData.Select(installment.Id, 10m));
        var earlier = FinancialHistoryTestData.DraftReconciliation(scenario, receipt, 90m, null, FinancialHistoryTestData.Select(installment.Id, 90m));
        var latest = FinancialHistoryTestData.DraftReconciliation(scenario, receipt, 80m, null, FinancialHistoryTestData.Select(installment.Id, 80m));
        var target = rejected switch
        {
            "unknown-reconciliation" => Guid.CreateVersion7(),
            "already-approved" => approved,
            "superseded-by-a-later-draft" => earlier,
            _ => latest
        };
        var reason = rejected switch
        {
            "reason-is-not-a-receipt-outcome" => FinancialReason.AllocationSelected,
            "exact-receipt-without-frozen-instruction" => FinancialReason.ExactReceipt,
            _ => FinancialReason.MismatchedReceipt
        };
        var version = scenario.History.Version;

        // Act
        var result = scenario.Tour.ApproveBookingReceiptReconciliation(scenario.Booking.Id, version, target, FinancialHistoryTestData.Approval(reason), TestStaffing.SoleAdmin);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.History.Version.ShouldBe(version);
        scenario.History.IsReceiptPending(receipt).ShouldBeTrue();
        scenario.Booking.AmountPaid.ShouldBe(10m);
    }

    [Fact]
    public void A_drafted_reconciliation_conflicts_when_its_installment_was_settled_by_another_receipt_meanwhile()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var first = scenario.RecordReceipt(100m, 0m, installment);
        var second = scenario.RecordReceipt(100m, 0m, installment);
        var drafted = FinancialHistoryTestData.DraftReconciliation(scenario, first, 100m, null, FinancialHistoryTestData.Select(installment.Id, 100m));
        FinancialHistoryTestData.Reconcile(scenario, second, 100m, null, FinancialHistoryTestData.Select(installment.Id, 100m));
        var version = scenario.History.Version;

        // Act
        var result = scenario.Tour.ApproveBookingReceiptReconciliation(scenario.Booking.Id, version, drafted,
            FinancialHistoryTestData.Approval(FinancialReason.MismatchedReceipt), TestStaffing.SoleAdmin);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.History.IsReceiptPending(first).ShouldBeTrue();
        scenario.History.Version.ShouldBe(version);
        scenario.Booking.AmountPaid.ShouldBe(100m);
    }

    [Fact]
    public void A_reversed_receipt_cannot_be_reconciled_and_reports_no_credit()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var receipt = scenario.RecordReceipt(100m, 0m, installment);
        var drafted = FinancialHistoryTestData.DraftReconciliation(scenario, receipt, 100m, null, FinancialHistoryTestData.Select(installment.Id, 100m));
        scenario.History.ClearDomainEvents();
        var reversal = scenario.Tour.ReverseBookingReceipt(scenario.Booking.Id, scenario.History.Version, receipt, FinancialHistoryTestData.Approval(FinancialReason.ReceiptError));

        // Act
        var approval = scenario.Tour.ApproveBookingReceiptReconciliation(scenario.Booking.Id, scenario.History.Version, drafted,
            FinancialHistoryTestData.Approval(FinancialReason.MismatchedReceipt), TestStaffing.SoleAdmin);
        var redraft = scenario.Tour.DraftBookingReceiptReconciliation(scenario.Booking.Id, scenario.History.Version, receipt, 100m, null, [], "owner", PaymentScenario.Now);

        // Assert
        reversal.IsSuccess.ShouldBeTrue();
        scenario.History.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<FinancialLifecycleDomainEvent>().Operation.ShouldBe("ReceiptReversed");
        approval.Status.ShouldBe(ResultStatus.Conflict);
        redraft.Status.ShouldBe(ResultStatus.Invalid);
        scenario.History.IsReceiptReversed(receipt).ShouldBeTrue();
        scenario.History.IsReceiptPending(receipt).ShouldBeFalse();
        scenario.History.UnallocatedCashCredit(receipt).ShouldBe(0m);
        scenario.History.GetReceiptRefundableCash(receipt).ShouldBe(0m);
    }

    [Theory]
    [InlineData("reason-is-not-a-receipt-error")]
    [InlineData("already-reversed")]
    [InlineData("unknown-receipt")]
    public void A_receipt_is_reversed_once_and_only_as_a_receipt_error(string rejected)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var receipt = scenario.RecordReceipt(100m, 0m, installment);
        var reversed = scenario.RecordReceipt(10m, 0m, installment);
        scenario.Tour.ReverseBookingReceipt(scenario.Booking.Id, scenario.History.Version, reversed, FinancialHistoryTestData.Approval(FinancialReason.ReceiptError)).IsSuccess.ShouldBeTrue();
        var target = rejected switch
        {
            "already-reversed" => reversed,
            "unknown-receipt" => Guid.CreateVersion7(),
            _ => receipt
        };
        var reason = rejected == "reason-is-not-a-receipt-error" ? FinancialReason.RefundRecordError : FinancialReason.ReceiptError;
        var version = scenario.History.Version;

        // Act
        var result = scenario.Tour.ReverseBookingReceipt(scenario.Booking.Id, version, target, FinancialHistoryTestData.Approval(reason));

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.History.ExportState().Reversals.ShouldHaveSingleItem().ReceiptId.ShouldBe(reversed);
        scenario.History.IsReceiptReversed(receipt).ShouldBeFalse();
        scenario.History.Version.ShouldBe(version);
    }

    [Fact]
    public void Reversing_a_reconciled_receipt_cancels_the_credit_it_funded()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var receipt = scenario.RecordReceipt(100m, 0m, installment);
        FinancialHistoryTestData.Reconcile(scenario, receipt, 100m, null, FinancialHistoryTestData.Select(installment.Id, 100m));
        var allocation = scenario.History.ExportState().Allocations.ShouldHaveSingleItem();

        // Act
        var result = scenario.Tour.ReverseBookingReceipt(scenario.Booking.Id, scenario.History.Version, receipt, FinancialHistoryTestData.Approval(FinancialReason.ReceiptError));

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.History.ExportState().Reversals.ShouldHaveSingleItem().AllocationIds.ShouldBe([allocation.Id]);
        scenario.History.GetAllocationActiveCredit(allocation.Id).ShouldBe(0m);
        scenario.History.GetInstallmentAllocatedCredit(installment.Id).ShouldBe(0m);
        scenario.History.GetReceiptUnallocatedCredit(receipt).ShouldBe(0m);
        scenario.Booking.RemainingBalance.ShouldBe(100m);
        BookingFinancialHistory.Restore(scenario.History.ExportState()).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Receipt_and_allocation_figures_of_unknown_records_are_empty()
    {
        // Arrange
        var scenario = new PaymentScenario();
        scenario.ApproveSchedule();
        var unknown = Guid.CreateVersion7();

        // Act
        var cashCredit = scenario.History.UnallocatedCashCredit(unknown);
        var activeAllocation = scenario.History.GetAllocationActiveCredit(unknown);
        var settledAt = scenario.History.GetReconciliationSettlementInstant(unknown);
        var instruction = scenario.History.GetReconciliationInstructionId(unknown);

        // Assert
        cashCredit.ShouldBe(0m);
        activeAllocation.ShouldBe(0m);
        settledAt.ShouldBeNull();
        instruction.ShouldBeNull();
        scenario.History.IsRefundCorrected(unknown).ShouldBeFalse();
        scenario.History.IsApprovalWithdrawn(unknown).ShouldBeFalse();
    }
}
