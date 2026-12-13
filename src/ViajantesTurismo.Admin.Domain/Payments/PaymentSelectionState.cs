namespace ViajantesTurismo.Admin.Domain.Payments;

/// <summary>Persisted amount selected for a target.</summary>
/// <param name="TargetId">Identifier of the selected installment or allocation.</param>
/// <param name="Amount">Selected amount.</param>
public sealed record PaymentSelectionState(Guid TargetId, decimal Amount)
{
    /// <inheritdoc />
    public override string ToString() => "PaymentSelectionState [redacted]";
}
