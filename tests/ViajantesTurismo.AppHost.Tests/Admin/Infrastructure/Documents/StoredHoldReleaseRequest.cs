namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

/// <summary>The stored columns of one hold release request, so a restore can be compared with its source.</summary>
/// <param name="Id">The request identifier.</param>
/// <param name="HoldId">The hold the request would release.</param>
/// <param name="DocumentLineageId">The lineage the hold restrains.</param>
/// <param name="ProposedBy">The opaque requesting actor.</param>
/// <param name="ReasonCode">The opaque release reason code.</param>
/// <param name="ProposedAt">When the release was requested.</param>
/// <param name="RequestActiveStaffCount">The active staff count read at the request.</param>
/// <param name="ApprovedBy">The opaque approving actor, when decided.</param>
/// <param name="ApprovedAt">When the release was approved, when decided.</param>
/// <param name="ApprovalActiveStaffCount">The active staff count read at the approval, when decided.</param>
internal sealed record StoredHoldReleaseRequest(
    Guid Id,
    Guid HoldId,
    Guid DocumentLineageId,
    string ProposedBy,
    string ReasonCode,
    DateTimeOffset ProposedAt,
    int RequestActiveStaffCount,
    string? ApprovedBy,
    DateTimeOffset? ApprovedAt,
    int? ApprovalActiveStaffCount);
