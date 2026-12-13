using SharedKernel.BuildingBlocks;
namespace ViajantesTurismo.Admin.Domain.Payments;

/// <summary>Persisted agreed exchange quote and its approval.</summary>
/// <param name="Id">Quote identifier.</param>
/// <param name="SettlementCurrency">Currency the quote settles in.</param>
/// <param name="Rate">Agreed settlement amount per unit of the currency the booking owes.</param>
/// <param name="Source">Where the rate was agreed.</param>
/// <param name="Reference">External reference of the agreement.</param>
/// <param name="AgreedAt">UTC instant the rate was agreed.</param>
/// <param name="ExpiresAt">Exclusive UTC expiry instant of the quote.</param>
/// <param name="ForRefund">Whether the quote is for refunds rather than payment instructions.</param>
/// <param name="CreatedBy">Actor who drafted the quote.</param>
/// <param name="CreatedAt">UTC instant the quote was drafted.</param>
/// <param name="Approval">Approval of the quote; null while it is a draft.</param>
public sealed record BookingQuoteState(Guid Id, Currency SettlementCurrency, decimal Rate, string Source, string Reference, DateTimeOffset AgreedAt, DateTimeOffset ExpiresAt, bool ForRefund, string CreatedBy, DateTimeOffset CreatedAt, FinancialApprovalState? Approval)
{
    /// <inheritdoc />
    public override string ToString() => "BookingQuoteState [redacted]";
}
