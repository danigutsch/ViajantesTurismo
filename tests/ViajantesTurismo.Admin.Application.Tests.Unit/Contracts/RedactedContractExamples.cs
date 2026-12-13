using ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Contracts;

/// <summary>Lists payment and privacy contracts that must not print their values.</summary>
internal static class RedactedContractExamples
{
    private static readonly DateTimeOffset RecordedAt = new(2030, 3, 4, 10, 30, 0, TimeSpan.Zero);

    /// <summary>Gets one populated instance of each redacted contract with the text it must print.</summary>
    public static TheoryData<object, string> All()
    {
        var allocation = new InstallmentAllocationDto { TargetId = Guid.CreateVersion7(), Amount = 125m };
        var recipient = new PaymentRecipientDto
        {
            SettlementCurrency = "EUR",
            Kind = PaymentAccountKindDto.Iban,
            RecipientName = "Private Recipient",
            Iban = "DE89370400440532013000",
            Bic = "COBADEFFXXX",
        };
        var account = new GetPaymentAccountDto
        {
            SettlementCurrency = "EUR",
            Id = Guid.CreateVersion7(),
            Version = 1,
            Label = "Private account label",
            Status = PaymentAccountStatusDto.Verified,
            Kind = PaymentAccountKindDto.Iban,
            RevisionId = Guid.CreateVersion7(),
            Revision = 1,
            MaskedIdentifier = "DE89 **** 3000",
            CreatedBy = "staff-author",
            CreatedAt = RecordedAt,
            VerificationMethod = PaymentAccountVerificationMethodDto.BankStatement,
            SelfApproved = false,
            ReviewOutcome = PaymentAccountReviewOutcomeDto.Approved,
            RequiresAttention = false,
        };

        return new TheoryData<object, string>
        {
            { allocation, "InstallmentAllocationDto [redacted]" },
            { recipient, "PaymentRecipientDto [redacted]" },
            { PaymentApplicationInputs.UsBankAccount, "UsBankAccountDto [redacted]" },
            { PaymentApplicationInputs.UsBankAccount.BankAddress, "PaymentAddressDto [redacted]" },
            { account, "GetPaymentAccountDto [redacted]" },
            { new GetPaymentAccountDetailsDto { Account = account, Recipient = recipient }, "GetPaymentAccountDetailsDto [redacted]" },
            { new CreatePaymentAccountDto { Label = "Private account label", Recipient = recipient }, "CreatePaymentAccountDto [redacted]" },
            {
                new UpdatePaymentAccountDto { ExpectedVersion = 1, Label = "Private account label", Recipient = recipient },
                "UpdatePaymentAccountDto [redacted]"
            },
            {
                new RetirePaymentAccountDto { ExpectedVersion = 1, Reason = PaymentAccountReasonDto.NoLongerUsed, Confirmed = true },
                "RetirePaymentAccountDto [redacted]"
            },
            {
                new ReviewPaymentAccountDto { ExpectedVersion = 1, Outcome = PaymentAccountReviewOutcomeDto.Approved },
                "ReviewPaymentAccountDto [redacted]"
            },
            {
                new VerifyPaymentAccountDto
                {
                    ExpectedVersion = 1,
                    Method = PaymentAccountVerificationMethodDto.BankConfirmation,
                    CheckedAt = RecordedAt,
                    IndependentCheckAttested = true,
                    Confirmed = true,
                },
                "VerifyPaymentAccountDto [redacted]"
            },
            {
                new WithdrawPaymentAccountVerificationDto { ExpectedVersion = 1, Confirmed = true },
                "WithdrawPaymentAccountVerificationDto [redacted]"
            },
            {
                new AllocatePaymentCreditDto
                {
                    ExpectedVersion = 1,
                    Allocations = [allocation],
                    Reason = FinancialReasonDto.AllocationSelected,
                    Confirmed = true,
                },
                "AllocatePaymentCreditDto [redacted]"
            },
            {
                new ApproveFinancialRecordDto { ExpectedVersion = 1, Reason = FinancialReasonDto.ExactReceipt, Confirmed = true },
                "ApproveFinancialRecordDto [redacted]"
            },
            { new ReviewFinancialRecordDto { ExpectedVersion = 1, ChangesRequested = true }, "ReviewFinancialRecordDto [redacted]" },
            {
                new CreateBookingReceiptDto
                {
                    ExpectedVersion = 1,
                    SettlementCurrency = "EUR",
                    Gross = 125m,
                    Fees = 0m,
                    PaymentDate = new DateOnly(2030, 3, 4),
                    Method = PaymentMethodDto.BankTransfer,
                    Reference = "PRIVATE-REFERENCE",
                    ProposedAllocations = [allocation],
                },
                "CreateBookingReceiptDto [redacted]"
            },
            {
                new CreatePaymentQuoteDto
                {
                    SettlementCurrency = "BRL",
                    ExpectedVersion = 1,
                    Rate = 6.05m,
                    Source = "Bank desk",
                    Reference = "PRIVATE-REFERENCE",
                    AgreedAt = RecordedAt,
                    ExpiresAt = RecordedAt.AddDays(1),
                    ForRefund = false,
                },
                "CreatePaymentQuoteDto [redacted]"
            },
            {
                new CreatePaymentRefundDto
                {
                    ExpectedVersion = 1,
                    ActualSettlement = 125m,
                    OriginalCashBasis = 125m,
                    CreditReversed = 125m,
                    AmountPayable = 125m,
                    ReversedAllocations = [allocation],
                    Reference = "PRIVATE-REFERENCE",
                    PerformedAt = RecordedAt,
                },
                "CreatePaymentRefundDto [redacted]"
            },
            {
                new CreatePaymentScheduleDto
                {
                    ExpectedVersion = 1,
                    Obligation = 125m,
                    Installments = [new PaymentInstallmentDto { Amount = 125m, DueDate = new DateOnly(2030, 4, 1) }],
                },
                "CreatePaymentScheduleDto [redacted]"
            },
            { new PaymentInstallmentDto { Amount = 125m, DueDate = new DateOnly(2030, 4, 1) }, "PaymentInstallmentDto [redacted]" },
            {
                new CreateReceiptReconciliationDto { ExpectedVersion = 1, Credit = 125m, Allocations = [allocation] },
                "CreateReceiptReconciliationDto [redacted]"
            },
            {
                new GeneratePaymentInstructionsDto
                {
                    ExpectedVersion = 1,
                    AccountId = Guid.CreateVersion7(),
                    ExpectedAccountVersion = 1,
                    InstallmentIds = [Guid.CreateVersion7()],
                },
                "GeneratePaymentInstructionsDto [redacted]"
            },
            {
                new GetSubjectCustomerExportDto
                {
                    FirstName = "Private",
                    LastName = "Subject",
                    Gender = "Female",
                    BirthDate = new DateOnly(1990, 1, 2),
                    Nationality = "Brazilian",
                    Occupation = "Engineer",
                    NationalId = "PRIVATE-ID",
                    IdNationality = "Brazilian",
                    Email = "private.subject@example.com",
                    Mobile = "+5511999999999",
                    Street = "Private Street 1",
                    Neighborhood = "Centro",
                    PostalCode = "01000-000",
                    City = "São Paulo",
                    State = "SP",
                    Country = "BR",
                    WeightKg = 60m,
                    HeightCentimeters = 170,
                    BikeType = "Regular",
                    RoomType = "DoubleOccupancy",
                    BedType = "DoubleBed",
                    EmergencyContactWithheld = true,
                    CompanionWithheld = false,
                    IsAnonymized = false,
                },
                "GetSubjectCustomerExportDto [redacted]"
            },
        };
    }
}
