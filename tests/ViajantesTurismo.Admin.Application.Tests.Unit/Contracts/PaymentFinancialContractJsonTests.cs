using System.Text.Json;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Contracts;

public sealed class PaymentFinancialContractJsonTests
{
    [Theory]
    [InlineData("", "history,windows,attentionRequested,receiptChoices,settlementQuoteChoices,refundQuoteChoices,approvedInstallmentChoices,proposedInstallmentChoices,activeAllocationChoices")]
    [InlineData("windows/0", "section,parentId,page,pageSize,totalCount,pageCount")]
    [InlineData("history", "bookingId,version,obligationCurrency,termsStale,approvedObligationEuro,outstandingEuro,unallocatedEuroCredit,businessDate,overdue,schedules,quotes,receipts,reconciliations,allocations,refunds,reversals,reviews")]
    [InlineData("history/schedules/0", "id,revision,obligationEuro,bookingPriceEuro,status,approvalWithdrawn,approval,installments")]
    [InlineData("history/schedules/0/installments/0", "id,euroAmount,dueDate,allocatedEuro,outstandingEuro")]
    [InlineData("history/schedules/0/approval", "createdBy,createdAt,approvedBy,approvedAt,approvalReason,selfApproved,activeStaffCount")]
    [InlineData("history/quotes/0", "id,brlPerEuro,source,reference,agreedAt,expiresAt,forRefund,approvalWithdrawn,approval")]
    [InlineData("history/receipts/0", "id,settlementCurrency,gross,fees,net,paymentDate,settledAt,reference,createdBy,createdAt,method,reversed,pendingReconciliation,approvedEuroCredit,unallocatedEuroCredit,unallocatedCashCredit,refundableCashBasis,settlementDifference")]
    [InlineData("history/reconciliations/0", "id,receiptId,euroCredit,quoteId,instructionId,allocations,approval")]
    [InlineData("history/reconciliations/0/allocations/0", "targetId,euroAmount")]
    [InlineData("history/allocations/0", "id,receiptId,installmentId,originalEuroCredit,activeEuroCredit")]
    [InlineData("history/refunds/0", "id,receiptId,originalCashBasis,euroCreditReversed,euroCashPayable,actualSettlement,fxDifference,quoteId,reference,performedAt,corrected,reversedAllocations,approval")]
    [InlineData("history/reversals/0", "allocationIds,euroAmount,id,targetId,operation,approvedBy,approvedAt,reason")]
    [InlineData("history/reviews/0", "targetId,targetRevision,reviewerId,reviewedAt,changesRequested")]
    public void Financial_page_puts_exactly_the_documented_members_on_the_wire(string path, string expectedMembers)
    {
        // Arrange
        ArgumentNullException.ThrowIfNull(path);
        var page = PaymentFinancialContractExamples.Page();

        // Act
        var json = JsonSerializer.SerializeToElement(page, PaymentFinancialContractJsonContext.Default.GetBookingFinancialPageDto);

        // Assert
        ContractWireShape.Names(ContractWireShape.At(json, path)).ShouldBe(expectedMembers);
    }

    [Fact]
    public void Financial_page_round_trips_its_records_and_choices()
    {
        // Arrange
        var page = PaymentFinancialContractExamples.Page();
        var json = JsonSerializer.Serialize(page, PaymentFinancialContractJsonContext.Default.GetBookingFinancialPageDto);

        // Act
        var restored = JsonSerializer.Deserialize(json, PaymentFinancialContractJsonContext.Default.GetBookingFinancialPageDto).ShouldNotBeNull();

        // Assert
        restored.Windows.ShouldHaveSingleItem().ShouldBe(page.Windows[0]);
        restored.AttentionRequested.ShouldBe(page.AttentionRequested);
        restored.ReceiptChoices.ShouldHaveSingleItem().ShouldBe(PaymentFinancialContractExamples.Receipt());
        restored.ApprovedInstallmentChoices.ShouldHaveSingleItem().ShouldBe(PaymentFinancialContractExamples.Installment());
        restored.ProposedInstallmentChoices.ShouldHaveSingleItem().OutstandingEuro.ShouldBe(500m);
        restored.ActiveAllocationChoices.ShouldHaveSingleItem().ShouldBe(PaymentFinancialContractExamples.Allocation());
        restored.SettlementQuoteChoices.ShouldHaveSingleItem().ShouldBe(PaymentFinancialContractExamples.Quote());
        restored.RefundQuoteChoices.ShouldHaveSingleItem().ForRefund.ShouldBeTrue();
        restored.History.Receipts.ShouldHaveSingleItem().ShouldBe(PaymentFinancialContractExamples.Receipt());
        restored.History.Reviews.ShouldHaveSingleItem().ShouldBe(PaymentFinancialContractExamples.Review());
        restored.History.Schedules.ShouldHaveSingleItem().Approval.ShouldBe(PaymentFinancialContractExamples.Approval());
        restored.History.Refunds.ShouldHaveSingleItem().FxDifference.ShouldBe(10m);
        restored.History.Reversals.ShouldHaveSingleItem().AllocationIds.ShouldBe(page.History.Reversals[0].AllocationIds);
        restored.History.Reconciliations.ShouldHaveSingleItem().InstructionId.ShouldBe(page.History.Reconciliations[0].InstructionId);
    }

    [Fact]
    public void Financial_responses_keep_money_and_references_out_of_their_text()
    {
        // Arrange
        var page = PaymentFinancialContractExamples.Page();

        // Act
        string[] texts =
        [
            page.ToString(),
            page.History.ToString(),
            page.History.Reviews[0].ToString(),
            page.History.Schedules[0].Approval.ToString(),
            page.History.Reconciliations[0].Allocations[0].ToString(),
        ];

        // Assert
        texts.ShouldBe(
        [
            "GetBookingFinancialPageDto [redacted]",
            "GetBookingFinancialHistoryDto [redacted]",
            "GetFinancialReviewDto [redacted]",
            "FinancialApprovalDto [redacted]",
            "InstallmentAllocationDto [redacted]",
        ]);
    }
}
