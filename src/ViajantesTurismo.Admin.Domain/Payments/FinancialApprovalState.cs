namespace ViajantesTurismo.Admin.Domain.Payments;

/// <summary>Persisted explicit approval of a financial action.</summary>
/// <param name="ActorId">Identifier of the approving actor.</param>
/// <param name="ApprovedAt">UTC approval instant.</param>
/// <param name="Reason">Reason code of the approval.</param>
/// <param name="ActiveStaffCount">Active staff count the completion used, or <see langword="null" /> when no staffing rule applied.</param>
public sealed record FinancialApprovalState(string ActorId, DateTimeOffset ApprovedAt, FinancialReason Reason, int? ActiveStaffCount = null)
{
    /// <inheritdoc />
    public override string ToString() => "FinancialApprovalState [redacted]";
}
