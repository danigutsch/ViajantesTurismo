using SharedKernel.Idempotency;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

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
    public static InstallmentAllocationDto Allocation(Guid targetId, decimal amount) => new()
    {
        TargetId = targetId,
        Amount = amount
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

    /// <summary>Builds a first schedule of 100 EUR with one installment of the given amount.</summary>
    public static CreatePaymentScheduleDto SingleInstallmentSchedule(decimal installmentAmount) => new()
    {
        ExpectedVersion = 0,
        Obligation = 100m,
        Installments = [new PaymentInstallmentDto { Amount = installmentAmount, DueDate = PaymentScenario.DueDate }]
    };

    /// <summary>Builds a BRL rate-6 bank quote agreed at the given instant that expires a day after the scenario instant.</summary>
    public static CreatePaymentQuoteDto BrlQuote(long expectedVersion, DateTimeOffset agreedAt) => new()
    {
        SettlementCurrency = "BRL",
        ExpectedVersion = expectedVersion,
        Rate = 6m,
        Source = "bank",
        Reference = "quote-1",
        AgreedAt = agreedAt,
        ExpiresAt = PaymentScenario.Now.AddDays(1),
        ForRefund = false
    };

    /// <summary>Builds a confirmed bank-statement verification, checked at the scenario instant, with an independent-check attestation.</summary>
    public static VerifyPaymentAccountDto Verification(long expectedVersion, PaymentAccountVerificationMethodDto method = PaymentAccountVerificationMethodDto.BankStatement) => new()
    {
        ExpectedVersion = expectedVersion,
        Method = method,
        CheckedAt = PaymentScenario.Now,
        IndependentCheckAttested = true,
        Confirmed = true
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

    /// <summary>Gets a US checking account whose ACH and wire routing numbers differ.</summary>
    public static UsBankAccountDto UsBankAccount => new()
    {
        AccountNumber = "000123456789",
        AccountType = UsAccountTypeDto.Checking,
        AchRoutingNumber = "021000021",
        WireRoutingNumber = "026009593",
        Bic = "CHASUS33",
        BankName = "Example Bank",
        BankAddress = new PaymentAddressDto { Street = "270 Park Avenue", City = "New York", State = "NY", PostalCode = "10017", Country = "US" },
        RecipientAddress = new PaymentAddressDto { Street = "Rua Augusta 100", City = "Lisboa", PostalCode = "1100-053", Country = "PT" }
    };

    /// <summary>Gets a valid USD recipient with the US bank account.</summary>
    public static PaymentRecipientDto UsBankRecipient => new()
    {
        SettlementCurrency = "USD",
        Kind = PaymentAccountKindDto.UsBank,
        RecipientName = "Recipient",
        UsBankAccount = UsBankAccount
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
