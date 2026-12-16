using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Domain.Payments;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>A payment instruction generated and then regenerated, so the new revision awaits acknowledgement of the changes.</summary>
/// <param name="Scenario">The scenario the instruction lives in.</param>
/// <param name="Account">The verified account the instruction pays into.</param>
/// <param name="Installment">The installment the instruction asks for.</param>
/// <param name="Stale">The first revision.</param>
/// <param name="Fresh">The regenerated revision.</param>
internal sealed record RegeneratedInstruction(PaymentApplicationScenario Scenario, PaymentAccount Account, PaymentInstallment Installment, Guid Stale, Guid Fresh)
{
    /// <summary>Generates an instruction as <c>owner</c> and regenerates it once.</summary>
    public static async Task<RegeneratedInstruction> Create(PaymentApplicationScenario scenario, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        var account = scenario.AddVerifiedAccount();
        var installment = scenario.Payments.ApproveSchedule();
        var stale = await scenario.GenerateInstruction(account, installment, quoteId: null, ct);
        var instruction = new RegeneratedInstruction(scenario, account, installment, stale, stale);
        var fresh = await instruction.Regenerate(stale, ct);
        return instruction with
        {
            Fresh = fresh
        };
    }

    /// <summary>Regenerates the revision as <c>owner</c> and returns the new revision.</summary>
    public async Task<Guid> Regenerate(Guid replaces, CancellationToken ct)
    {
        var command = new GeneratePaymentInstructionsCommand(Scenario.BookingId, replaces,
            Scenario.GenerateInput(Account, [Installment.Id], quoteId: null, Scenario.DocumentVersion(replaces)), "owner", PaymentApplicationInputs.Key());
        var regenerated = await Scenario.GenerateHandler().Handle(command, ct);
        return regenerated.IsSuccess ? regenerated.Value : throw new InvalidOperationException("The instruction could not be regenerated.");
    }
}
