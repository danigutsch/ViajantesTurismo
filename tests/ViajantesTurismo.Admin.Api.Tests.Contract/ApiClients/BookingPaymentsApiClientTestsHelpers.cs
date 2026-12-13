using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

/// <summary>
/// Sends each booking financial command with a representative request for the client tests.
/// </summary>
internal static class BookingPaymentsApiClientTestsHelpers
{
    /// <summary>The booking every command targets.</summary>
    public static readonly Guid BookingId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    /// <summary>The schedule, quote, receipt, reconciliation, refund or record a command targets.</summary>
    public static readonly Guid RecordId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    /// <summary>Sends the named command with expected version 7 and the given idempotency key.</summary>
    public static async Task<HttpOutcome<GetPaymentCommandResultDto>> Send(
        BookingPaymentsApiClient sut, string command, string key, CancellationToken ct)
    {
        var approve = new ApproveFinancialRecordDto { ExpectedVersion = 7, Reason = FinancialReasonDto.TermsChanged, Confirmed = true };
        InstallmentAllocationDto[] allocations = [new() { TargetId = RecordId, Amount = 400m }];
        var allocate = new AllocatePaymentCreditDto
        {
            ExpectedVersion = 7,
            Allocations = allocations,
            Reason = FinancialReasonDto.AllocationSelected,
            Confirmed = true,
        };
        return command switch
        {
            "DraftSchedule" => await sut.DraftSchedule(BookingId, new CreatePaymentScheduleDto
            {
                ExpectedVersion = 7,
                Obligation = 1200m,
                Installments = [new PaymentInstallmentDto { Amount = 1200m, DueDate = new DateOnly(2027, 1, 15) }],
            }, key, ct),
            "ApproveSchedule" => await sut.ApproveSchedule(BookingId, RecordId, approve, key, ct),
            "DraftQuote" => await sut.DraftQuote(BookingId, new CreatePaymentQuoteDto
            {
                SettlementCurrency = "BRL",
                ExpectedVersion = 7,
                Rate = 6.1m,
                Source = "Bank desk",
                Reference = "QUOTE-1",
                AgreedAt = new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero),
                ExpiresAt = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero),
                ForRefund = false,
            }, key, ct),
            "ApproveQuote" => await sut.ApproveQuote(BookingId, RecordId, approve, key, ct),
            "RecordReceipt" => await sut.RecordReceipt(BookingId, new CreateBookingReceiptDto
            {
                ExpectedVersion = 7,
                SettlementCurrency = "EUR",
                Gross = 400m,
                Fees = 0m,
                PaymentDate = new DateOnly(2026, 12, 9),
                Method = PaymentMethodDto.BankTransfer,
                Reference = "RECEIPT-1",
                ProposedAllocations = allocations,
            }, key, ct),
            "DraftReconciliation" => await sut.DraftReconciliation(BookingId, RecordId, new CreateReceiptReconciliationDto
            {
                ExpectedVersion = 7,
                Credit = 400m,
                Allocations = allocations,
            }, key, ct),
            "ApproveReconciliation" => await sut.ApproveReconciliation(BookingId, RecordId, approve, key, ct),
            "Allocate" => await sut.Allocate(BookingId, RecordId, allocate, key, ct),
            "ReleaseAllocations" => await sut.ReleaseAllocations(BookingId, allocate, key, ct),
            "ReverseReceipt" => await sut.ReverseReceipt(BookingId, RecordId, approve, key, ct),
            "DraftRefund" => await sut.DraftRefund(BookingId, RecordId, new CreatePaymentRefundDto
            {
                ExpectedVersion = 7,
                ActualSettlement = 400m,
                OriginalCashBasis = 400m,
                CreditReversed = 400m,
                AmountPayable = 400m,
                ReversedAllocations = allocations,
                Reference = "REFUND-1",
                PerformedAt = new DateTimeOffset(2026, 12, 9, 11, 0, 0, TimeSpan.Zero),
            }, key, ct),
            "ApproveRefund" => await sut.ApproveRefund(BookingId, RecordId, approve, key, ct),
            "CorrectRefund" => await sut.CorrectRefund(BookingId, RecordId, approve, key, ct),
            "Review" => await sut.Review(BookingId, RecordId, new ReviewFinancialRecordDto { ExpectedVersion = 7, ChangesRequested = true }, key, ct),
            "WithdrawApproval" => await sut.WithdrawApproval(BookingId, RecordId, approve, key, ct),
            _ => throw new ArgumentOutOfRangeException(nameof(command), command, null),
        };
    }
}
