using System.Collections.Immutable;

namespace ViajantesTurismo.Admin.Domain.Payments;

/// <summary>Persisted approved reversal of a receipt.</summary>
/// <param name="Id">Reversal identifier.</param>
/// <param name="ReceiptId">Identifier of the reversed receipt.</param>
/// <param name="AllocationIds">Identifiers of the allocations undone.</param>
/// <param name="Approval">Approval of the reversal.</param>
public sealed record PaymentReceiptReversalState(Guid Id, Guid ReceiptId, ImmutableArray<Guid> AllocationIds, FinancialApprovalState Approval)
{
    /// <inheritdoc />
    public override string ToString() => "PaymentReceiptReversalState [redacted]";
}
