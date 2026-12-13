using System.Collections.Immutable;

namespace ViajantesTurismo.Admin.Domain.Payments;

/// <summary>Persisted reconciliation of a receipt into credit in the tour's currency.</summary>
/// <param name="Id">Reconciliation identifier.</param>
/// <param name="ReceiptId">Identifier of the reconciled receipt.</param>
/// <param name="Credit">Credit the receipt is worth, in the tour's currency.</param>
/// <param name="QuoteId">Identifier of the quote used; null when the receipt is in the tour's currency.</param>
/// <param name="InstructionId">Identifier of the matched payment instruction, if any.</param>
/// <param name="Allocations">Proposed allocations of the credit.</param>
/// <param name="CreatedBy">Actor who drafted the reconciliation.</param>
/// <param name="CreatedAt">UTC draft instant.</param>
/// <param name="Approval">Approval; null while it is a draft.</param>
public sealed record ReceiptReconciliationState(Guid Id, Guid ReceiptId, decimal Credit, Guid? QuoteId, Guid? InstructionId, ImmutableArray<PaymentSelectionState> Allocations, string CreatedBy, DateTimeOffset CreatedAt, FinancialApprovalState? Approval)
{
    /// <inheritdoc />
    public override string ToString() => "ReceiptReconciliationState [redacted]";
}
