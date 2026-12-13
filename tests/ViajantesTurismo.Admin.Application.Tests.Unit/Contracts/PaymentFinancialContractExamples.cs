using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Contracts;

/// <summary>Builds fully populated booking financial responses for the contract tests.</summary>
internal static class PaymentFinancialContractExamples
{
    private static readonly DateTimeOffset RecordedAt = new(2030, 3, 4, 10, 30, 0, TimeSpan.Zero);

    /// <summary>Builds an approval that names both the author and the approver.</summary>
    public static FinancialApprovalDto Approval() => new()
    {
        CreatedBy = "staff-author",
        CreatedAt = RecordedAt,
        ApprovedBy = "staff-approver",
        ApprovedAt = RecordedAt.AddHours(1),
        ApprovalReason = FinancialReasonDto.InitialObligation,
        SelfApproved = false,
        ActiveStaffCount = 2,
    };

    /// <summary>Builds an installment that is half allocated.</summary>
    public static GetPaymentInstallmentDto Installment() => new()
    {
        Id = new Guid("0198f2a0-0000-7000-8000-0000000000a1"),
        Amount = 500m,
        DueDate = new DateOnly(2030, 4, 1),
        Allocated = 250m,
        Outstanding = 250m,
    };

    /// <summary>Builds a settled bank-transfer receipt.</summary>
    public static GetBookingReceiptDto Receipt() => new()
    {
        Id = new Guid("0198f2a0-0000-7000-8000-0000000000b1"),
        SettlementCurrency = "BRL",
        Gross = 1500m,
        Fees = 12.5m,
        Net = 1487.5m,
        PaymentDate = new DateOnly(2030, 3, 3),
        SettledAt = RecordedAt,
        Reference = "TRANSFER-77",
        CreatedBy = "staff-author",
        CreatedAt = RecordedAt,
        Method = PaymentMethodDto.BankTransfer,
        Reversed = false,
        PendingReconciliation = true,
        ApprovedCredit = 250m,
        UnallocatedCredit = 10m,
        UnallocatedCashCredit = 60m,
        RefundableCashBasis = 1487.5m,
        SettlementDifference = -2.5m,
    };

    /// <summary>Builds an approved settlement quote.</summary>
    public static GetPaymentQuoteDto Quote() => new()
    {
        SettlementCurrency = "BRL",
        Id = new Guid("0198f2a0-0000-7000-8000-0000000000c1"),
        Rate = 6.05m,
        Source = "Bank desk",
        Reference = "QUOTE-9",
        AgreedAt = RecordedAt,
        ExpiresAt = RecordedAt.AddDays(2),
        ForRefund = false,
        ApprovalWithdrawn = false,
        Approval = Approval(),
    };

    /// <summary>Builds an allocation of a receipt to an installment.</summary>
    public static GetPaymentAllocationDto Allocation() => new()
    {
        Id = new Guid("0198f2a0-0000-7000-8000-0000000000d1"),
        ReceiptId = Receipt().Id,
        InstallmentId = Installment().Id,
        OriginalCredit = 250m,
        ActiveCredit = 200m,
    };

    /// <summary>Builds a review that requests changes.</summary>
    public static GetFinancialReviewDto Review() => new()
    {
        TargetId = Receipt().Id,
        TargetRevision = 3,
        ReviewerId = "staff-reviewer",
        ReviewedAt = RecordedAt,
        ChangesRequested = true,
    };

    /// <summary>Builds a history with one record in every section.</summary>
    public static GetBookingFinancialHistoryDto History() => new()
    {
        BookingId = new Guid("0198f2a0-0000-7000-8000-0000000000e1"),
        Version = 7,
        ObligationCurrency = "EUR",
        TermsStale = true,
        ApprovedObligation = 1000m,
        Outstanding = 750m,
        UnallocatedCredit = 10m,
        BusinessDate = new DateOnly(2030, 3, 4),
        Overdue = true,
        Schedules =
        [
            new GetPaymentScheduleDto
            {
                Id = new Guid("0198f2a0-0000-7000-8000-0000000000f1"),
                Revision = 2,
                Obligation = 1000m,
                BookingPrice = 1000m,
                Status = PaymentScheduleStatusDto.Approved,
                ApprovalWithdrawn = false,
                Approval = Approval(),
                Installments = [Installment()],
            },
        ],
        Quotes = [Quote()],
        Receipts = [Receipt()],
        Reconciliations =
        [
            new GetReceiptReconciliationDto
            {
                Id = new Guid("0198f2a0-0000-7000-8000-000000000101"),
                ReceiptId = Receipt().Id,
                Credit = 250m,
                QuoteId = Quote().Id,
                InstructionId = new Guid("0198f2a0-0000-7000-8000-000000000102"),
                Allocations = [new InstallmentAllocationDto { TargetId = Installment().Id, Amount = 250m }],
                Approval = Approval(),
            },
        ],
        Allocations = [Allocation()],
        Refunds =
        [
            new GetPaymentRefundDto
            {
                Id = new Guid("0198f2a0-0000-7000-8000-000000000111"),
                ReceiptId = Receipt().Id,
                OriginalCashBasis = 300m,
                CreditReversed = 50m,
                AmountPayable = 50m,
                ActualSettlement = 310m,
                FxDifference = 10m,
                QuoteId = Quote().Id,
                Reference = "REFUND-4",
                PerformedAt = RecordedAt,
                Corrected = true,
                ReversedAllocations = [new InstallmentAllocationDto { TargetId = Allocation().Id, Amount = 50m }],
                Approval = Approval(),
            },
        ],
        Reversals =
        [
            new GetFinancialReversalDto
            {
                AllocationIds = [Allocation().Id],
                Amount = 50m,
                Id = new Guid("0198f2a0-0000-7000-8000-000000000121"),
                TargetId = Receipt().Id,
                Operation = "receipt",
                ApprovedBy = "staff-approver",
                ApprovedAt = RecordedAt,
                Reason = FinancialReasonDto.ReceiptError,
            },
        ],
        Reviews = [Review()],
    };

    /// <summary>Builds a page that carries every choice list and one window.</summary>
    public static GetBookingFinancialPageDto Page() => new()
    {
        History = History(),
        Windows = [new BookingFinancialPageWindowDto(BookingFinancialSection.Receipts, Receipt().Id, 2, 25, 51, 3)],
        AttentionRequested = [Receipt().Id],
        ReceiptChoices = [Receipt()],
        SettlementQuoteChoices = [Quote()],
        RefundQuoteChoices = [Quote() with { ForRefund = true }],
        ApprovedInstallmentChoices = [Installment()],
        ProposedInstallmentChoices = [Installment() with { Allocated = 0m, Outstanding = 500m }],
        ActiveAllocationChoices = [Allocation()],
    };
}
