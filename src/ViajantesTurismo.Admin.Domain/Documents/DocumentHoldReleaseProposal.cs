namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>The recorded fields of a hold release request, enough to make the same request pending again after a restore.</summary>
/// <param name="RequestId">The release request identifier.</param>
/// <param name="HoldId">The hold the request would release.</param>
/// <param name="DocumentLineageId">The document lineage the hold restrains.</param>
/// <param name="ProposedBy">The opaque identifier of the requesting actor.</param>
/// <param name="ReasonCode">The opaque release reason code.</param>
/// <param name="ProposedAt">When the release was requested, in UTC.</param>
/// <param name="ActiveStaffCount">The active staff count read when the release was requested.</param>
public sealed record DocumentHoldReleaseProposal(
    Guid RequestId,
    Guid HoldId,
    Guid DocumentLineageId,
    string ProposedBy,
    string ReasonCode,
    DateTimeOffset ProposedAt,
    int ActiveStaffCount);
