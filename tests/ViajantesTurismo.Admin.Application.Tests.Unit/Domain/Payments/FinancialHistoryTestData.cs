using SharedKernel.BuildingBlocks;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Payments;

/// <summary>Builds approvals, quotes, receipts and accounts for the booking financial rule tests.</summary>
internal static class FinancialHistoryTestData
{
    /// <summary>The business date matching <see cref="PaymentScenario.Now" />.</summary>
    public static DateOnly BusinessDate => new(2030, 1, 5);

    /// <summary>Creates a confirmed approval at the scenario instant.</summary>
    public static FinancialApproval Approval(FinancialReason reason, string actorId = "owner") =>
        FinancialApproval.Create(actorId, PaymentScenario.Now, reason, true).Value;

    /// <summary>Selects an exact amount for an installment or allocation.</summary>
    public static InstallmentAllocation Select(Guid targetId, decimal amount) => InstallmentAllocation.Create(targetId, amount).Value;

    /// <summary>Drafts and approves first terms with one installment per amount, due on consecutive days.</summary>
    public static PaymentInstallment[] ApproveSchedule(PaymentScenario scenario, params decimal[] amounts)
    {
        var installments = amounts.Select((amount, index) => PaymentInstallment.Create(amount, PaymentScenario.DueDate.AddDays(index)).Value).ToArray();
        var draft = scenario.Tour.DraftBookingPaymentSchedule(scenario.Booking.Id, scenario.Booking.FinancialHistory?.Version ?? 0, amounts.Sum(), installments, "owner", PaymentScenario.Now).Value;
        scenario.Tour.ApproveBookingPaymentSchedule(scenario.Booking.Id, scenario.History.Version, draft, Approval(FinancialReason.InitialObligation), TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        return installments;
    }

    /// <summary>Drafts a quote agreed at the scenario instant and valid for one hour.</summary>
    public static Guid DraftQuote(PaymentScenario scenario, decimal rate, bool forRefund) =>
        DraftQuote(scenario, rate, forRefund, PaymentScenario.Now, PaymentScenario.Now.AddHours(1));

    /// <summary>Drafts a BRL quote with explicit agreement and expiry instants, recorded at the scenario instant.</summary>
    public static Guid DraftQuote(PaymentScenario scenario, decimal rate, bool forRefund, DateTimeOffset agreedAt, DateTimeOffset expiresAt)
    {
        var now = PaymentScenario.Now;
        return DraftQuote(scenario, AgreedFxQuote.Create(Currency.Brl, rate, "bank", "agreement", agreedAt, expiresAt, now).Value, forRefund).Value;
    }

    /// <summary>Drafts and approves a quote into the given currency, agreed at the scenario instant and valid for one hour.</summary>
    public static Guid ApproveQuote(PaymentScenario scenario, Currency settlementCurrency, decimal rate, bool forRefund)
    {
        var quote = DraftQuote(scenario, Terms(settlementCurrency, rate), forRefund).Value;
        ApproveQuote(scenario, quote);
        return quote;
    }

    /// <summary>Agrees a rate into the given currency at the scenario instant, valid for one hour.</summary>
    public static AgreedFxQuote Terms(Currency settlementCurrency, decimal rate) =>
        AgreedFxQuote.Create(settlementCurrency, rate, "bank", "agreement", PaymentScenario.Now, PaymentScenario.Now.AddHours(1), PaymentScenario.Now).Value;

    /// <summary>Drafts a quote with the given terms, recorded at the scenario instant.</summary>
    public static Result<Guid> DraftQuote(PaymentScenario scenario, AgreedFxQuote terms, bool forRefund)
    {
        var now = PaymentScenario.Now;
        return scenario.Tour.DraftBookingPaymentQuote(scenario.Booking.Id, scenario.Booking.FinancialHistory?.Version ?? 0, terms, forRefund, "owner", now);
    }

    /// <summary>Drafts and approves a quote agreed at the scenario instant and valid for one hour.</summary>
    public static Guid ApproveQuote(PaymentScenario scenario, decimal rate, bool forRefund) =>
        ApproveQuote(scenario, rate, forRefund, PaymentScenario.Now, PaymentScenario.Now.AddHours(1));

    /// <summary>Drafts and approves a quote with explicit agreement and expiry instants.</summary>
    public static Guid ApproveQuote(PaymentScenario scenario, decimal rate, bool forRefund, DateTimeOffset agreedAt, DateTimeOffset expiresAt)
    {
        var quote = DraftQuote(scenario, rate, forRefund, agreedAt, expiresAt);
        ApproveQuote(scenario, quote);
        return quote;
    }

    private static void ApproveQuote(PaymentScenario scenario, Guid quote) =>
        scenario.Tour.ApproveBookingPaymentQuote(scenario.Booking.Id, scenario.History.Version, quote, Approval(FinancialReason.QuoteAgreed), TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();

    /// <summary>Records a receipt in the given currency, settled at the scenario instant with one proposed allocation.</summary>
    public static Guid RecordReceipt(PaymentScenario scenario, Currency currency, decimal gross, PaymentInstallment installment, decimal proposedCredit) =>
        scenario.Tour.RecordBookingReceipt(scenario.Booking.Id, scenario.History.Version, ReceiptSettlement.Create(currency, gross, 0m).Value,
            BusinessDate, PaymentScenario.Now, PaymentMethod.BankTransfer, "receipt", [Select(installment.Id, proposedCredit)], "owner", PaymentScenario.Now, BusinessDate).Value;

    /// <summary>Records a BRL receipt settled at the scenario instant with one proposed allocation.</summary>
    public static Guid RecordBrlReceipt(PaymentScenario scenario, decimal gross, PaymentInstallment installment, decimal proposedEuro) =>
        RecordBrlReceipt(scenario, gross, installment, proposedEuro, PaymentScenario.Now);

    /// <summary>Records a BRL receipt with one proposed allocation and the given bank settlement evidence.</summary>
    public static Guid RecordBrlReceipt(PaymentScenario scenario, decimal gross, PaymentInstallment installment, decimal proposedEuro, DateTimeOffset? settledAt) =>
        scenario.Tour.RecordBookingReceipt(scenario.Booking.Id, scenario.History.Version, ReceiptSettlement.Create(Currency.Brl, gross, 0m).Value,
            BusinessDate, settledAt, PaymentMethod.BankTransfer, "brl-receipt", [Select(installment.Id, proposedEuro)], "owner", PaymentScenario.Now, BusinessDate).Value;

    /// <summary>Drafts a reconciliation crediting a receipt with the given allocations.</summary>
    public static Guid DraftReconciliation(PaymentScenario scenario, Guid receipt, decimal credit, Guid? quote, params InstallmentAllocation[] allocations) =>
        scenario.Tour.DraftBookingReceiptReconciliation(scenario.Booking.Id, scenario.History.Version, receipt, credit, quote, allocations, "owner", PaymentScenario.Now).Value;

    /// <summary>Drafts and approves a reconciliation as a mismatched receipt.</summary>
    public static Guid Reconcile(PaymentScenario scenario, Guid receipt, decimal credit, Guid? quote, params InstallmentAllocation[] allocations)
    {
        var reconciliation = DraftReconciliation(scenario, receipt, credit, quote, allocations);
        scenario.Tour.ApproveBookingReceiptReconciliation(scenario.Booking.Id, scenario.History.Version, reconciliation,
            Approval(FinancialReason.MismatchedReceipt), TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        return reconciliation;
    }

    /// <summary>Drafts and approves a EUR refund of a receipt without reversing allocations.</summary>
    public static Guid ApproveEuroRefund(PaymentScenario scenario, Guid receipt, decimal cash, decimal creditReversed, params InstallmentAllocation[] reversed)
    {
        var refund = scenario.Tour.DraftBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, receipt, cash, creditReversed, cash, null,
            reversed, "refund", PaymentScenario.Now, "owner", PaymentScenario.Now).Value;
        scenario.Tour.ApproveBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, refund, Approval(FinancialReason.RefundPerformed), TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        return refund;
    }

    /// <summary>Creates a EUR IBAN account verified by <c>owner</c> at the scenario instant.</summary>
    public static PaymentAccount VerifiedEuroAccount()
    {
        var now = PaymentScenario.Now;
        var account = PaymentAccount.Create(Guid.CreateVersion7(), "EUR", PaymentRecipientDetails.CreateIban("Recipient", "DE89370400440532013000", "COBADEFFXXX", Currency.Eur).Value, "owner", now).Value;
        account.Verify(account.Version, "owner", now, PaymentAccountVerificationMethod.BankStatement, now, true, true, TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        return account;
    }

    /// <summary>Creates a BRL Pix account verified by <c>owner</c> at the scenario instant.</summary>
    public static PaymentAccount VerifiedPixAccount()
    {
        var now = PaymentScenario.Now;
        var account = PaymentAccount.Create(Guid.CreateVersion7(), "Pix", PaymentRecipientDetails.CreatePix("Recipient", PixKeyType.Email, "payment@example.com").Value, "owner", now).Value;
        account.Verify(account.Version, "owner", now, PaymentAccountVerificationMethod.BankStatement, now, true, true, TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        return account;
    }
}
