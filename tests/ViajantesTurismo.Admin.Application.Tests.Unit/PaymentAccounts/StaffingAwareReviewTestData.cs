using SharedKernel.BuildingBlocks;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

/// <summary>Builds drafts created by <c>owner</c> for the staffing-aware review tests.</summary>
internal static class StaffingAwareReviewTestData
{
    /// <summary>Creates a draft account created by <c>owner</c>.</summary>
    public static PaymentAccount DraftAccount()
    {
        var recipient = PaymentRecipientDetails.CreateIban("Recipient", "DE89370400440532013000", "COBADEFFXXX", Currency.Eur).Value;
        return PaymentAccount.Create(Guid.CreateVersion7(), "EUR account", recipient, "owner", PaymentScenario.Now).Value;
    }

    /// <summary>Verifies the current revision as the given actor with the given active staff.</summary>
    public static Result Verify(PaymentAccount account, string actorId, ActiveStaff staffing) =>
        account.Verify(account.Version, actorId, PaymentScenario.Now, PaymentAccountVerificationMethod.BankStatement, PaymentScenario.Now, true, true, staffing);

    /// <summary>Drafts a one-installment schedule created by <c>owner</c>.</summary>
    public static Guid DraftSchedule(PaymentScenario scenario)
    {
        var installment = PaymentInstallment.Create(100m, PaymentScenario.DueDate).Value;
        return scenario.Tour.DraftBookingPaymentSchedule(scenario.Booking.Id, 0, 100m, [installment], "owner", PaymentScenario.Now).Value;
    }

    /// <summary>Approves a schedule as the given actor with the given active staff.</summary>
    public static Result<Guid> ApproveSchedule(PaymentScenario scenario, Guid schedule, string actorId, ActiveStaff staffing) =>
        scenario.Tour.ApproveBookingPaymentSchedule(scenario.Booking.Id, scenario.History.Version, schedule,
            FinancialApproval.Create(actorId, PaymentScenario.Now, FinancialReason.InitialObligation, true).Value, staffing);

    /// <summary>Drafts an FX quote created by <c>owner</c>.</summary>
    public static Guid DraftQuote(PaymentScenario scenario)
    {
        var terms = AgreedFxQuote.Create(Currency.Brl, 6m, "bank", "quote-1", PaymentScenario.Now, PaymentScenario.Now.AddDays(1), PaymentScenario.Now).Value;
        return scenario.Tour.DraftBookingPaymentQuote(scenario.Booking.Id, scenario.History.Version, terms, false, "owner", PaymentScenario.Now).Value;
    }

    /// <summary>Creates the terms of a second FX quote agreed at the instant.</summary>
    public static AgreedFxQuote QuoteTermsAt(DateTimeOffset at) =>
        AgreedFxQuote.Create(Currency.Brl, 6m, "bank", "quote-2", at, at.AddDays(1), at).Value;
}
