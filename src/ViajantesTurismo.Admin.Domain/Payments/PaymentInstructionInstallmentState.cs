namespace ViajantesTurismo.Admin.Domain.Payments;

/// <summary>Persisted installment selected by a frozen payment instruction.</summary>
/// <param name="InstallmentId">Identifier of the selected installment.</param>
/// <param name="DueDate">Civil calendar due date.</param>
/// <param name="ObligationAmount">Outstanding amount selected, in the tour's currency.</param>
/// <param name="SettlementAmount">Settlement-currency amount assigned to this installment.</param>
/// <param name="RoundingAdjustment">Difference from rounding this installment independently.</param>
public sealed record PaymentInstructionInstallmentState(Guid InstallmentId, DateOnly DueDate, decimal ObligationAmount, decimal SettlementAmount, decimal RoundingAdjustment)
{
    /// <inheritdoc />
    public override string ToString() => "PaymentInstructionInstallmentState [redacted]";
}
