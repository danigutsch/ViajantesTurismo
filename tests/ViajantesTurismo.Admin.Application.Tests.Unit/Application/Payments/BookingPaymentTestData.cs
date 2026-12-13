using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Brings a booking's financial history to the state a command handler test starts from, acting as <c>owner</c> the sole Admin.</summary>
internal static class BookingPaymentTestData
{
    /// <summary>Drafts a refund of 50 EUR of unallocated cash against the receipt and returns its identifier.</summary>
    public static Guid DraftRefund(PaymentApplicationScenario scenario, Guid receiptId) =>
        scenario.Payments.Tour.DraftBookingPaymentRefund(scenario.BookingId, scenario.HistoryVersion, receiptId, 50m, 0m, 50m, null, [], "return",
            PaymentScenario.Now, "owner", PaymentScenario.Now).Value;

    /// <summary>Drafts and approves a refund of 50 EUR against the receipt and returns its identifier.</summary>
    public static Guid ApproveRefund(PaymentApplicationScenario scenario, Guid receiptId)
    {
        var refund = DraftRefund(scenario, receiptId);
        Approve(scenario.Payments.Tour.ApproveBookingPaymentRefund(scenario.BookingId, scenario.HistoryVersion, refund,
            Approval(FinancialReason.RefundPerformed), TestStaffing.SoleAdmin).IsSuccess);
        return refund;
    }

    /// <summary>
    /// Pays a 100 EUR schedule in full, then replaces it with an approved 80 EUR schedule, leaving the historical allocation on the old installment.
    /// </summary>
    public static ReplacedSchedule ReplacePaidSchedule(PaymentApplicationScenario scenario)
    {
        var tour = scenario.Payments.Tour;
        var original = scenario.Payments.ApproveSchedule();
        var receipt = scenario.Payments.RecordReceipt(100m, 0m, original);
        var reconciliation = tour.DraftBookingReceiptReconciliation(scenario.BookingId, scenario.HistoryVersion, receipt, 100m, null,
            [InstallmentAllocation.Create(original.Id, 100m).Value], "owner", PaymentScenario.Now).Value;
        Approve(tour.ApproveBookingReceiptReconciliation(scenario.BookingId, scenario.HistoryVersion, reconciliation,
            Approval(FinancialReason.MismatchedReceipt), TestStaffing.SoleAdmin).IsSuccess);
        var historical = scenario.Payments.History.ExportState().Allocations.Single();
        var replacement = PaymentInstallment.Create(80m, PaymentScenario.DueDate).Value;
        var revision = tour.DraftBookingPaymentSchedule(scenario.BookingId, scenario.HistoryVersion, 80m, [replacement], "owner", PaymentScenario.Now).Value;
        Approve(tour.ApproveBookingPaymentSchedule(scenario.BookingId, scenario.HistoryVersion, revision,
            Approval(FinancialReason.TermsChanged), TestStaffing.SoleAdmin).IsSuccess);
        return new ReplacedSchedule(receipt, historical.Id, replacement.Id);
    }

    /// <summary>Records a 100 EUR receipt that lost 5 EUR in fees and approves crediting the remaining 95 EUR to the installment.</summary>
    public static Guid PayNetOfFees(PaymentApplicationScenario scenario, PaymentInstallment installment)
    {
        var receipt = scenario.Payments.RecordReceipt(100m, 5m, installment);
        var reconciliation = scenario.Payments.Tour.DraftBookingReceiptReconciliation(scenario.BookingId, scenario.HistoryVersion, receipt, 95m, null,
            [InstallmentAllocation.Create(installment.Id, 95m).Value], "owner", PaymentScenario.Now).Value;
        Approve(scenario.Payments.Tour.ApproveBookingReceiptReconciliation(scenario.BookingId, scenario.HistoryVersion, reconciliation,
            Approval(FinancialReason.FeeDifference), TestStaffing.SoleAdmin).IsSuccess);
        return receipt;
    }

    /// <summary>Releases the historical allocation left behind by <see cref="ReplacePaidSchedule"/>.</summary>
    public static void ReleaseAllocation(PaymentApplicationScenario scenario, Guid allocationId) =>
        Approve(scenario.Payments.Tour.ReleaseBookingPaymentAllocations(scenario.BookingId, scenario.HistoryVersion,
            [InstallmentAllocation.Create(allocationId, 100m).Value], Approval(FinancialReason.AllocationSelected)).IsSuccess);

    /// <summary>Records a EUR receipt of 120 against the installment and drafts its reconciliation, crediting 100 EUR to the installment.</summary>
    public static Guid DraftExcessReconciliation(PaymentApplicationScenario scenario, PaymentInstallment installment)
    {
        var receipt = scenario.Payments.RecordReceipt(120m, 0m, installment);
        return scenario.Payments.Tour.DraftBookingReceiptReconciliation(scenario.BookingId, scenario.HistoryVersion, receipt, 120m, null,
            [InstallmentAllocation.Create(installment.Id, 100m).Value], "owner", PaymentScenario.Now).Value;
    }

    /// <summary>
    /// Records a 100 EUR receipt carrying the given reference and settlement instant, and drafts its reconciliation against the instruction.
    /// </summary>
    public static Guid DraftInstructedReconciliation(
        PaymentApplicationScenario scenario, PaymentInstallment installment, Guid instructionId, string reference, DateTimeOffset settledAt)
    {
        var tour = scenario.Payments.Tour;
        var recordedAt = scenario.Clock.CurrentInstant;
        var businessDate = DateOnly.FromDateTime(recordedAt.UtcDateTime);
        var selection = InstallmentAllocation.Create(installment.Id, 100m).Value;
        var receipt = tour.RecordBookingReceipt(scenario.BookingId, scenario.HistoryVersion, ReceiptSettlement.Create(Currency.Eur, 100m, 0m).Value,
            DateOnly.FromDateTime(settledAt.UtcDateTime), settledAt, PaymentMethod.BankTransfer, reference, [selection], "owner", recordedAt, businessDate).Value;
        return tour.DraftBookingReceiptReconciliation(scenario.BookingId, scenario.HistoryVersion, receipt, 100m, null, [selection], "owner", recordedAt, instructionId).Value;
    }

    private static FinancialApproval Approval(FinancialReason reason) => FinancialApproval.Create("owner", PaymentScenario.Now, reason, true).Value;

    private static void Approve(bool succeeded)
    {
        if (!succeeded)
        {
            throw new InvalidOperationException("The booking's financial history could not be prepared.");
        }
    }
}
