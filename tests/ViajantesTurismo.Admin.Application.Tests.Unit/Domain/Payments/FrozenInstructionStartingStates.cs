using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Domain.Payments;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Payments;

/// <summary>Named starting states for the tests of frozen payment instructions.</summary>
internal static class FrozenInstructionStartingStates
{
    /// <summary>
    /// A EUR booking with an approved 100 EUR installment, and the instruction frozen for that installment
    /// against a verified EUR account at the scenario instant.
    /// </summary>
    /// <param name="reference">The reference the instruction is frozen with.</param>
    public static (PaymentScenario Scenario, PaymentInstallment Installment, PaymentAccount Account, FrozenPaymentInstruction Instruction) FrozenForVerifiedEuroAccount(string reference = "reference")
    {
        var (scenario, installment) = PaymentScenario.WithApprovedSchedule();
        var account = FinancialHistoryTestData.VerifiedEuroAccount();
        var instruction = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, account, [installment.Id], null, reference, PaymentScenario.Now).Value;
        return (scenario, installment, account, instruction);
    }
}
