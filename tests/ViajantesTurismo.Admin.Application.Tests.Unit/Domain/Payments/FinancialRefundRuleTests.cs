using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Payments;

/// <summary>Protects the rules for drafting, approving and correcting refunds of received cash.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class FinancialRefundRuleTests
{
    [Theory]
    [InlineData("unknown-receipt")]
    [InlineData("reversed-receipt")]
    [InlineData("sub-cent-cash-basis")]
    [InlineData("zero-cash-basis")]
    [InlineData("sub-cent-credit-reversed")]
    [InlineData("negative-credit-reversed")]
    [InlineData("sub-cent-cash-payable")]
    [InlineData("zero-cash-payable")]
    [InlineData("duplicate-allocation")]
    [InlineData("blank-reference")]
    [InlineData("missing-performed-instant")]
    [InlineData("local-performed-instant")]
    [InlineData("performed-after-recording")]
    [InlineData("performed-before-the-receipt-settled")]
    public void A_refund_draft_needs_a_live_receipt_exact_positive_cash_and_a_performed_instant_after_settlement(string invalid)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var now = PaymentScenario.Now;
        var live = scenario.RecordReceipt(100m, 0m, installment);
        var reversed = scenario.RecordReceipt(10m, 0m, installment);
        scenario.Tour.ReverseBookingReceipt(scenario.Booking.Id, scenario.History.Version, reversed, FinancialHistoryTestData.Approval(FinancialReason.ReceiptError)).IsSuccess.ShouldBeTrue();
        var receipt = invalid switch
        {
            "unknown-receipt" => Guid.CreateVersion7(),
            "reversed-receipt" => reversed,
            _ => live
        };
        var cashBasis = invalid switch
        {
            "sub-cent-cash-basis" => 10.001m,
            "zero-cash-basis" => 0m,
            _ => 10m
        };
        var creditReversed = invalid switch
        {
            "sub-cent-credit-reversed" => 0.001m,
            "negative-credit-reversed" => -1m,
            _ => 0m
        };
        var cashPayable = invalid switch
        {
            "sub-cent-cash-payable" => 10.001m,
            "zero-cash-payable" => 0m,
            _ => 10m
        };
        var target = Guid.CreateVersion7();
        IReadOnlyList<InstallmentAllocation> reversedAllocations = invalid == "duplicate-allocation"
            ? [FinancialHistoryTestData.Select(target, 1m), FinancialHistoryTestData.Select(target, 1m)]
            : [];
        var reference = invalid == "blank-reference" ? " " : "refund";
        var performedAt = invalid switch
        {
            "missing-performed-instant" => default,
            "local-performed-instant" => now.ToOffset(TimeSpan.FromHours(1)),
            "performed-after-recording" => now.AddSeconds(1),
            "performed-before-the-receipt-settled" => now.AddSeconds(-1),
            _ => now
        };
        var version = scenario.History.Version;

        // Act
        var result = scenario.Tour.DraftBookingPaymentRefund(scenario.Booking.Id, version, receipt, cashBasis, creditReversed, cashPayable, null,
            reversedAllocations, reference, performedAt, "owner", now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["refund"]);
        scenario.History.ExportState().Refunds.ShouldBeEmpty();
        scenario.History.Version.ShouldBe(version);
    }

    [Theory]
    [InlineData(true, 10)]
    [InlineData(false, 11)]
    public void A_euro_refund_pays_back_exactly_its_cash_basis_without_any_quote(bool withQuote, int cashPayable)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var receipt = scenario.RecordReceipt(100m, 0m, installment);
        var refundQuote = FinancialHistoryTestData.ApproveQuote(scenario, 5m, true);
        var version = scenario.History.Version;

        // Act
        var result = scenario.Tour.DraftBookingPaymentRefund(scenario.Booking.Id, version, receipt, 10m, 0m, cashPayable, withQuote ? refundQuote : null,
            [], "refund", PaymentScenario.Now, "owner", PaymentScenario.Now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["refundSettlement"]);
        scenario.History.ExportState().Refunds.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("no-quote")]
    [InlineData("payment-quote")]
    [InlineData("draft-refund-quote")]
    [InlineData("withdrawn-refund-quote")]
    [InlineData("refund-quote-agreed-before-the-cash-arrived")]
    public void A_real_refund_needs_its_own_approved_refund_quote_agreed_after_the_cash_arrived(string invalid)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var now = PaymentScenario.Now;
        var paymentQuote = FinancialHistoryTestData.ApproveQuote(scenario, 5m, false);
        var draftQuote = FinancialHistoryTestData.DraftQuote(scenario, 6m, true);
        var withdrawnQuote = FinancialHistoryTestData.ApproveQuote(scenario, 6m, true);
        scenario.Tour.WithdrawBookingFinancialApproval(scenario.Booking.Id, scenario.History.Version, withdrawnQuote,
            FinancialHistoryTestData.Approval(FinancialReason.ApprovalWithdrawn)).IsSuccess.ShouldBeTrue();
        var earlyQuote = FinancialHistoryTestData.ApproveQuote(scenario, 6m, true, now.AddHours(-1), now.AddHours(1));
        var receipt = FinancialHistoryTestData.RecordBrlReceipt(scenario, 500m, installment, 100m);
        FinancialHistoryTestData.Reconcile(scenario, receipt, 100m, paymentQuote, FinancialHistoryTestData.Select(installment.Id, 100m));
        Guid? quote = invalid switch
        {
            "no-quote" => null,
            "payment-quote" => paymentQuote,
            "draft-refund-quote" => draftQuote,
            "withdrawn-refund-quote" => withdrawnQuote,
            _ => earlyQuote
        };
        var version = scenario.History.Version;

        // Act
        var result = scenario.Tour.DraftBookingPaymentRefund(scenario.Booking.Id, version, receipt, 50m, 0m, 10m, quote, [], "refund", now, "owner", now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["refundQuote"]);
        scenario.History.ExportState().Refunds.ShouldBeEmpty();
        scenario.History.Version.ShouldBe(version);
    }

    [Fact]
    public void A_real_refund_performed_outside_the_validity_of_its_refund_quote_is_rejected()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var now = PaymentScenario.Now;
        var refundQuote = FinancialHistoryTestData.ApproveQuote(scenario, 6m, true);
        var receipt = FinancialHistoryTestData.RecordBrlReceipt(scenario, 500m, installment, 100m, settledAt: null);

        // Act
        var result = scenario.Tour.DraftBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, receipt, 60m, 0m, 10m, refundQuote,
            [], "refund", now.AddSeconds(-1), "owner", now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["refundQuote"]);
        scenario.History.ExportState().Refunds.ShouldBeEmpty();
    }

    [Fact]
    public void A_real_refund_whose_converted_cash_rounds_to_nothing_is_rejected()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var now = PaymentScenario.Now;
        var refundQuote = FinancialHistoryTestData.ApproveQuote(scenario, 0.001m, true);
        var receipt = FinancialHistoryTestData.RecordBrlReceipt(scenario, 500m, installment, 100m);

        // Act
        var result = scenario.Tour.DraftBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, receipt, 1m, 0m, 0.01m, refundQuote,
            [], "refund", now, "owner", now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["refundSettlement"]);
        scenario.History.ExportState().Refunds.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("cash-above-the-receipt", 10001, 0, false, 0)]
    [InlineData("credit-above-the-approved-credit", 7000, 6001, false, 0)]
    [InlineData("cash-below-the-credit-reversed", 1000, 2000, false, 0)]
    [InlineData("uncredited-cash-above-what-remains", 5000, 0, false, 0)]
    [InlineData("allocation-of-another-receipt", 1000, 1000, true, 1000)]
    [InlineData("allocation-above-its-remaining-credit", 6000, 6000, false, 4001)]
    [InlineData("allocation-above-the-credit-reversed", 1000, 1000, false, 1001)]
    [InlineData("applied-credit-without-its-allocation", 3000, 3000, false, 0)]
    public void A_refund_stays_within_the_received_cash_the_approved_credit_and_the_allocations_it_reverses(
        string invalid, int cashCents, int creditReversedCents, bool foreignAllocation, int reversedCents)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var receipt = scenario.RecordReceipt(100m, 0m, installment);
        FinancialHistoryTestData.Reconcile(scenario, receipt, 60m, null, FinancialHistoryTestData.Select(installment.Id, 40m));
        var allocation = scenario.History.ExportState().Allocations.ShouldHaveSingleItem().Id;
        var other = scenario.RecordReceipt(20m, 0m, installment);
        FinancialHistoryTestData.Reconcile(scenario, other, 20m, null, FinancialHistoryTestData.Select(installment.Id, 20m));
        var otherAllocation = scenario.History.ExportState().Allocations.ShouldHaveSingleItem(item => item.ReceiptId == other).Id;
        var cash = cashCents / 100m;
        var creditReversed = creditReversedCents / 100m;
        IReadOnlyList<InstallmentAllocation> reversed = reversedCents == 0
            ? []
            : [FinancialHistoryTestData.Select(foreignAllocation ? otherAllocation : allocation, reversedCents / 100m)];
        var version = scenario.History.Version;

        // Act
        var result = scenario.Tour.DraftBookingPaymentRefund(scenario.Booking.Id, version, receipt, cash, creditReversed, cash, null,
            reversed, "refund", PaymentScenario.Now, "owner", PaymentScenario.Now);

        // Assert
        invalid.ShouldNotBeEmpty();
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["refundBalance"]);
        scenario.History.ExportState().Refunds.ShouldBeEmpty();
        scenario.History.Version.ShouldBe(version);
    }

    [Fact]
    public void Approving_a_refund_of_applied_credit_reopens_the_installment_and_reduces_the_refundable_cash()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var receipt = scenario.RecordReceipt(100m, 0m, installment);
        FinancialHistoryTestData.Reconcile(scenario, receipt, 100m, null, FinancialHistoryTestData.Select(installment.Id, 100m));
        var allocation = scenario.History.ExportState().Allocations.ShouldHaveSingleItem().Id;
        var refund = scenario.Tour.DraftBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, receipt, 30m, 30m, 30m, null,
            [FinancialHistoryTestData.Select(allocation, 30m)], "refund", PaymentScenario.Now, "owner", PaymentScenario.Now).Value;
        scenario.History.ClearDomainEvents();

        // Act
        var result = scenario.Tour.ApproveBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, refund,
            FinancialHistoryTestData.Approval(FinancialReason.RefundPerformed), TestStaffing.SoleAdmin);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.History.GetAllocationActiveCredit(allocation).ShouldBe(70m);
        scenario.History.GetReceiptRefundableCash(receipt).ShouldBe(70m);
        scenario.Booking.RemainingBalance.ShouldBe(30m);
        var recorded = scenario.History.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<FinancialLifecycleDomainEvent>();
        recorded.Operation.ShouldBe("RefundApproved");
        recorded.Reason.ShouldBe(FinancialReason.RefundPerformed);
        recorded.SelfApproved.ShouldBeTrue();
        recorded.ActiveStaffCount.ShouldBe(1);
    }

    [Theory]
    [InlineData("unknown-refund")]
    [InlineData("already-approved")]
    [InlineData("reason-is-not-a-performed-refund")]
    public void A_refund_is_approved_once_and_only_as_a_performed_refund(string rejected)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var receipt = scenario.RecordReceipt(100m, 0m, installment);
        var approved = FinancialHistoryTestData.ApproveEuroRefund(scenario, receipt, 10m, 0m);
        var draft = scenario.Tour.DraftBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, receipt, 10m, 0m, 10m, null,
            [], "refund", PaymentScenario.Now, "owner", PaymentScenario.Now).Value;
        var target = rejected switch
        {
            "unknown-refund" => Guid.CreateVersion7(),
            "already-approved" => approved,
            _ => draft
        };
        var reason = rejected == "reason-is-not-a-performed-refund" ? FinancialReason.RefundRecordError : FinancialReason.RefundPerformed;
        var version = scenario.History.Version;

        // Act
        var result = scenario.Tour.ApproveBookingPaymentRefund(scenario.Booking.Id, version, target, FinancialHistoryTestData.Approval(reason), TestStaffing.SoleAdmin);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.History.GetReceiptRefundableCash(receipt).ShouldBe(90m);
        scenario.History.Version.ShouldBe(version);
    }

    [Fact]
    public void Two_drafted_refunds_of_the_same_cash_cannot_both_be_approved()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var receipt = scenario.RecordReceipt(100m, 0m, installment);
        var first = scenario.Tour.DraftBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, receipt, 100m, 0m, 100m, null,
            [], "first", PaymentScenario.Now, "owner", PaymentScenario.Now).Value;
        var second = scenario.Tour.DraftBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, receipt, 100m, 0m, 100m, null,
            [], "second", PaymentScenario.Now, "owner", PaymentScenario.Now).Value;
        scenario.Tour.ApproveBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, first,
            FinancialHistoryTestData.Approval(FinancialReason.RefundPerformed), TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();

        // Act
        var result = scenario.Tour.ApproveBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, second,
            FinancialHistoryTestData.Approval(FinancialReason.RefundPerformed), TestStaffing.SoleAdmin);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.History.GetReceiptRefundableCash(receipt).ShouldBe(0m);
        scenario.History.ExportState().Refunds.ShouldHaveSingleItem(item => item.Approval is not null).Id.ShouldBe(first);
    }

    [Fact]
    public void A_drafted_refund_cannot_be_approved_after_its_receipt_was_reversed()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var receipt = scenario.RecordReceipt(100m, 0m, installment);
        var refund = scenario.Tour.DraftBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, receipt, 10m, 0m, 10m, null,
            [], "refund", PaymentScenario.Now, "owner", PaymentScenario.Now).Value;
        scenario.Tour.ReverseBookingReceipt(scenario.Booking.Id, scenario.History.Version, receipt, FinancialHistoryTestData.Approval(FinancialReason.ReceiptError)).IsSuccess.ShouldBeTrue();

        // Act
        var result = scenario.Tour.ApproveBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, refund,
            FinancialHistoryTestData.Approval(FinancialReason.RefundPerformed), TestStaffing.SoleAdmin);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.History.ExportState().Refunds.ShouldHaveSingleItem().Approval.ShouldBeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_real_refund_cannot_be_approved_once_its_quote_was_withdrawn_or_used_by_another_refund(bool withdrawn)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var now = PaymentScenario.Now;
        var refundQuote = FinancialHistoryTestData.ApproveQuote(scenario, 6m, true);
        var receipt = FinancialHistoryTestData.RecordBrlReceipt(scenario, 500m, installment, 100m);
        var first = scenario.Tour.DraftBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, receipt, 60m, 0m, 10m, refundQuote, [], "first", now, "owner", now).Value;
        var second = scenario.Tour.DraftBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, receipt, 60m, 0m, 10m, refundQuote, [], "second", now, "owner", now).Value;
        var prerequisite = withdrawn
            ? scenario.Tour.WithdrawBookingFinancialApproval(scenario.Booking.Id, scenario.History.Version, refundQuote, FinancialHistoryTestData.Approval(FinancialReason.ApprovalWithdrawn))
            : scenario.Tour.ApproveBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, first, FinancialHistoryTestData.Approval(FinancialReason.RefundPerformed), TestStaffing.SoleAdmin);
        prerequisite.IsSuccess.ShouldBeTrue();

        // Act
        var result = scenario.Tour.ApproveBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, second,
            FinancialHistoryTestData.Approval(FinancialReason.RefundPerformed), TestStaffing.SoleAdmin);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.History.ExportState().Refunds.ShouldHaveSingleItem(item => item.Id == second).Approval.ShouldBeNull();
        scenario.History.GetReceiptRefundableCash(receipt).ShouldBe(withdrawn ? 500m : 440m);
    }

    [Theory]
    [InlineData("reason-is-not-a-record-error")]
    [InlineData("unknown-refund")]
    [InlineData("draft-refund")]
    [InlineData("already-corrected")]
    public void Only_an_approved_refund_can_be_corrected_and_only_once_as_a_record_error(string rejected)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var receipt = scenario.RecordReceipt(100m, 0m, installment);
        var approved = FinancialHistoryTestData.ApproveEuroRefund(scenario, receipt, 10m, 0m);
        var corrected = FinancialHistoryTestData.ApproveEuroRefund(scenario, receipt, 5m, 0m);
        scenario.Tour.CorrectBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, corrected,
            FinancialHistoryTestData.Approval(FinancialReason.RefundRecordError)).IsSuccess.ShouldBeTrue();
        var draft = scenario.Tour.DraftBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, receipt, 10m, 0m, 10m, null,
            [], "refund", PaymentScenario.Now, "owner", PaymentScenario.Now).Value;
        var target = rejected switch
        {
            "unknown-refund" => Guid.CreateVersion7(),
            "draft-refund" => draft,
            "already-corrected" => corrected,
            _ => approved
        };
        var reason = rejected == "reason-is-not-a-record-error" ? FinancialReason.RefundPerformed : FinancialReason.RefundRecordError;
        var version = scenario.History.Version;

        // Act
        var result = scenario.Tour.CorrectBookingPaymentRefund(scenario.Booking.Id, version, target, FinancialHistoryTestData.Approval(reason));

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.History.ExportState().RefundCorrections.ShouldHaveSingleItem().RefundId.ShouldBe(corrected);
        scenario.History.GetReceiptRefundableCash(receipt).ShouldBe(90m);
        scenario.History.Version.ShouldBe(version);
    }

    [Fact]
    public void Correcting_a_refund_record_restores_the_refundable_cash_and_keeps_the_refund_on_record()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var receipt = scenario.RecordReceipt(100m, 0m, installment);
        var refund = FinancialHistoryTestData.ApproveEuroRefund(scenario, receipt, 10m, 0m);
        scenario.History.ClearDomainEvents();

        // Act
        var result = scenario.Tour.CorrectBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, refund,
            FinancialHistoryTestData.Approval(FinancialReason.RefundRecordError));

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.History.IsRefundCorrected(refund).ShouldBeTrue();
        scenario.History.GetReceiptRefundableCash(receipt).ShouldBe(100m);
        scenario.History.ExportState().Refunds.ShouldHaveSingleItem().Id.ShouldBe(refund);
        var recorded = scenario.History.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<FinancialLifecycleDomainEvent>();
        recorded.Operation.ShouldBe("RefundRecordCorrected");
        recorded.Reason.ShouldBe(FinancialReason.RefundRecordError);
        recorded.TargetId.ShouldBe(result.Value);
    }
}
