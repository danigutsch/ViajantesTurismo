namespace ViajantesTurismo.Admin.Domain.Payments;

/// <summary>Persisted allocation of receipt credit to an installment.</summary>
/// <param name="Id">Allocation identifier.</param>
/// <param name="ReceiptId">Identifier of the funding receipt.</param>
/// <param name="InstallmentId">Identifier of the credited installment.</param>
/// <param name="Amount">Amount allocated.</param>
/// <param name="CreatedBy">Actor who created the allocation.</param>
/// <param name="CreatedAt">UTC creation instant.</param>
public sealed record PaymentAllocationState(Guid Id, Guid ReceiptId, Guid InstallmentId, decimal Amount, string CreatedBy, DateTimeOffset CreatedAt)
{
    /// <inheritdoc />
    public override string ToString() => "PaymentAllocationState [redacted]";
}
