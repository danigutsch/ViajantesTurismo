using SharedKernel.Idempotency;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Creates each booking and account payment command by name, with synthetic inputs, for display tests.</summary>
internal static class PaymentCommandExamples
{
    /// <summary>A recipient name that must never appear in a command's display text.</summary>
    internal const string RecipientName = "Synthetic Payee";

    /// <summary>A receipt reference that must never appear in a command's display text.</summary>
    internal const string Reference = "synthetic-reference";

    /// <summary>Creates the named command against the given booking or account.</summary>
    internal static object Create(string commandName, Guid resourceId, IdempotencyKey key)
    {
        var target = Guid.CreateVersion7();
        var approval = PaymentApplicationInputs.Approval(1, FinancialReasonDto.InitialObligation);
        var credit = PaymentApplicationInputs.Credit(1, FinancialReasonDto.AllocationSelected, []);
        var recipient = PaymentApplicationInputs.IbanRecipient(RecipientName);
        return commandName switch
        {
            nameof(AllocateBookingPaymentCommand) => new AllocateBookingPaymentCommand(resourceId, target, credit, "actor", key),
            nameof(ReleaseBookingPaymentAllocationsCommand) => new ReleaseBookingPaymentAllocationsCommand(resourceId, credit, "actor", key),
            nameof(ApproveBookingPaymentQuoteCommand) => new ApproveBookingPaymentQuoteCommand(resourceId, target, approval, "actor", key),
            nameof(ApproveBookingPaymentRefundCommand) => new ApproveBookingPaymentRefundCommand(resourceId, target, approval, "actor", key),
            nameof(ApproveBookingPaymentScheduleCommand) => new ApproveBookingPaymentScheduleCommand(resourceId, target, approval, "actor", key),
            nameof(ApproveBookingReceiptReconciliationCommand) => new ApproveBookingReceiptReconciliationCommand(resourceId, target, approval, "actor", key),
            nameof(CorrectBookingPaymentRefundCommand) => new CorrectBookingPaymentRefundCommand(resourceId, target, approval, "actor", key),
            nameof(ReverseBookingReceiptCommand) => new ReverseBookingReceiptCommand(resourceId, target, approval, "actor", key),
            nameof(WithdrawBookingFinancialApprovalCommand) => new WithdrawBookingFinancialApprovalCommand(resourceId, target, approval, "actor", key),
            nameof(ReviewBookingFinancialRecordCommand) => new ReviewBookingFinancialRecordCommand(resourceId, target,
                new ReviewFinancialRecordDto { ExpectedVersion = 1, ChangesRequested = false }, "actor", key),
            nameof(RecordBookingReceiptCommand) => new RecordBookingReceiptCommand(resourceId,
                PaymentApplicationInputs.Receipt(1, 100m, Reference, PaymentScenario.Now, []), "actor", key),
            nameof(DraftBookingPaymentScheduleCommand) => new DraftBookingPaymentScheduleCommand(resourceId,
                new CreatePaymentScheduleDto { ExpectedVersion = 0, Obligation = 100m, Installments = [] }, "actor", key),
            nameof(DraftBookingPaymentQuoteCommand) => new DraftBookingPaymentQuoteCommand(resourceId, new CreatePaymentQuoteDto
            {
                SettlementCurrency = "BRL",
                ExpectedVersion = 1,
                Rate = 6m,
                Source = "bank",
                Reference = Reference,
                AgreedAt = PaymentScenario.Now,
                ExpiresAt = PaymentScenario.Now.AddDays(1),
                ForRefund = false
            }, "actor", key),
            nameof(DraftBookingPaymentRefundCommand) => new DraftBookingPaymentRefundCommand(resourceId, target, new CreatePaymentRefundDto
            {
                ExpectedVersion = 1,
                ActualSettlement = 50m,
                OriginalCashBasis = 50m,
                CreditReversed = 0m,
                AmountPayable = 50m,
                ReversedAllocations = [],
                Reference = Reference,
                PerformedAt = PaymentScenario.Now
            }, "actor", key),
            nameof(DraftBookingReceiptReconciliationCommand) => new DraftBookingReceiptReconciliationCommand(resourceId, target,
                new CreateReceiptReconciliationDto { ExpectedVersion = 1, Credit = 100m, Allocations = [] }, "actor", key),
            nameof(UpdatePaymentAccountCommand) => new UpdatePaymentAccountCommand(resourceId,
                new UpdatePaymentAccountDto { ExpectedVersion = 1, Label = "label", Recipient = recipient }, "actor", key),
            nameof(VerifyPaymentAccountCommand) => new VerifyPaymentAccountCommand(resourceId, new VerifyPaymentAccountDto
            {
                ExpectedVersion = 1,
                Method = PaymentAccountVerificationMethodDto.BankStatement,
                CheckedAt = PaymentScenario.Now,
                IndependentCheckAttested = true,
                Confirmed = true
            }, "actor", key),
            nameof(RetirePaymentAccountCommand) => new RetirePaymentAccountCommand(resourceId,
                new RetirePaymentAccountDto { ExpectedVersion = 1, Reason = PaymentAccountReasonDto.NoLongerUsed, Confirmed = true }, "actor", key),
            nameof(ReviewPaymentAccountCommand) => new ReviewPaymentAccountCommand(resourceId,
                new ReviewPaymentAccountDto { ExpectedVersion = 1, Outcome = PaymentAccountReviewOutcomeDto.Approved }, "actor", key),
            nameof(WithdrawPaymentAccountVerificationCommand) => new WithdrawPaymentAccountVerificationCommand(resourceId,
                new WithdrawPaymentAccountVerificationDto { ExpectedVersion = 1, Confirmed = true }, "actor", key),
            _ => throw new ArgumentOutOfRangeException(nameof(commandName))
        };
    }
}
