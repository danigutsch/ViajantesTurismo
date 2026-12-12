using SharedKernel.Idempotency;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Builds the request payloads and idempotency keys used by the payment command handler tests.</summary>
internal static class PaymentApplicationInputs
{
    /// <summary>A financial reason value outside the contract, as a tampered request would carry.</summary>
    public const FinancialReasonDto UndefinedReason = (FinancialReasonDto)999;

    /// <summary>Creates a new idempotency key, so each command in a scenario is a distinct operation.</summary>
    public static IdempotencyKey Key() => IdempotencyKey.From("payment-test-" + Guid.CreateVersion7().ToString("N"));

    /// <summary>Builds an approval decision for a financial record.</summary>
    public static ApproveFinancialRecordDto Approval(long expectedVersion, FinancialReasonDto reason, bool confirmed = true) => new()
    {
        ExpectedVersion = expectedVersion,
        Reason = reason,
        Confirmed = confirmed
    };

    /// <summary>Builds one EUR selection against an installment or an existing allocation.</summary>
    public static InstallmentAllocationDto Allocation(Guid targetId, decimal euroAmount) => new()
    {
        TargetId = targetId,
        EuroAmount = euroAmount
    };

    /// <summary>Builds a confirmed allocation or release request.</summary>
    public static AllocatePaymentCreditDto Credit(long expectedVersion, FinancialReasonDto reason, IReadOnlyList<InstallmentAllocationDto> allocations, bool confirmed = true) => new()
    {
        ExpectedVersion = expectedVersion,
        Allocations = allocations,
        Reason = reason,
        Confirmed = confirmed
    };

    /// <summary>Builds a lifecycle change for an instruction revision.</summary>
    public static UpdatePaymentInstructionsDto Change(long expectedDocumentVersion, FinancialReasonDto reason, bool confirmed = true) => new()
    {
        ExpectedDocumentVersion = expectedDocumentVersion,
        Reason = reason,
        Confirmed = confirmed
    };

    /// <summary>Builds a valid EUR IBAN recipient.</summary>
    public static PaymentRecipientDto IbanRecipient(string recipientName = "Recipient") => new()
    {
        SettlementCurrency = "EUR",
        Kind = PaymentAccountKindDto.Iban,
        RecipientName = recipientName,
        Iban = "DE89370400440532013000",
        Bic = "COBADEFFXXX"
    };

    /// <summary>Builds a EUR bank-transfer receipt settled at the given instant.</summary>
    public static CreateBookingReceiptDto Receipt(
        long expectedVersion, decimal gross, string reference, DateTimeOffset settledAt, IReadOnlyList<InstallmentAllocationDto> proposedAllocations) => new()
        {
            ExpectedVersion = expectedVersion,
            SettlementCurrency = "EUR",
            Gross = gross,
            Fees = 0m,
            PaymentDate = DateOnly.FromDateTime(settledAt.UtcDateTime),
            SettledAt = settledAt,
            Method = PaymentMethodDto.BankTransfer,
            Reference = reference,
            ProposedAllocations = proposedAllocations
        };
}
