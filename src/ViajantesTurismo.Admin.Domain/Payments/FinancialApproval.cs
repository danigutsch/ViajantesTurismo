using SharedKernel.Domain;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Payments;

/// <summary>An explicit Admin approval captured separately from draft creation; self-approval is permitted.</summary>
public sealed class FinancialApproval : ValueObject
{
    private FinancialApproval(string actorId, DateTimeOffset approvedAt, FinancialReason reason, int? activeStaffCount = null)
    {
        ActorId = actorId;
        ApprovedAt = approvedAt;
        Reason = reason;
        ActiveStaffCount = activeStaffCount;
    }
    /// <summary>Gets the authenticated approver identifier.</summary>
    public string ActorId
    {
        get;
    }
    /// <summary>Gets the controlled UTC approval instant.</summary>
    public DateTimeOffset ApprovedAt
    {
        get;
    }
    /// <summary>Gets the required reason code.</summary>
    public FinancialReason Reason
    {
        get;
    }
    /// <summary>Gets the active staff count a staffing-aware completion used, or <see langword="null" /> when no staffing rule applied.</summary>
    public int? ActiveStaffCount
    {
        get;
    }
    /// <summary>Creates approval only after an explicit confirmation of the current summary.</summary>
    public static Result<FinancialApproval> Create(string actorId, DateTimeOffset now, FinancialReason reason, bool confirmed) =>
        confirmed && ValidActor(actorId) && now != default && now.Offset == TimeSpan.Zero && reason != FinancialReason.None && Enum.IsDefined(reason)
            ? Result.Ok(new FinancialApproval(actorId, now, reason)) : FinancialErrors.Invalid("approval").ConvertError<FinancialApproval>();
    /// <summary>Returns this approval stamped with the active staff count a staffing-aware completion used.</summary>
    internal FinancialApproval WithActiveStaffCount(int? activeStaffCount) => new(ActorId, ApprovedAt, Reason, activeStaffCount);
    /// <summary>Checks that an actor identifier is non-blank, at most 256 characters and free of control characters.</summary>
    internal static bool ValidActor(string? actorId) => !string.IsNullOrWhiteSpace(actorId) && actorId.Length <= 256 && !actorId.Any(char.IsControl);
    /// <inheritdoc />
    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return ActorId;
        yield return ApprovedAt;
        yield return Reason;
        yield return ActiveStaffCount;
    }
}
