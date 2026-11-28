using SharedKernel.AuditTrail;

namespace ViajantesTurismo.Admin.Domain.Privacy;

/// <summary>
/// Metadata-only evidence of a data-subject request change. It names the case by identifier and never holds the case
/// reference, the evidence reference, a reason code or any personal data of the subject.
/// </summary>
/// <param name="Id">The audit entry identifier.</param>
/// <param name="CaseId">The changed case.</param>
/// <param name="Action">The audited action.</param>
/// <param name="Status">The case status after the change.</param>
/// <param name="ActorId">The authenticated opaque subject that made the change.</param>
/// <param name="ActiveStaffCount">The active staff count an erasure decision used.</param>
/// <param name="VerificationMethod">The verification method of an identity verification.</param>
/// <param name="RefusalReason">The retention exception of a refused erasure.</param>
/// <param name="ErasedRecordCount">The number of records a completed erasure removed or anonymized.</param>
/// <param name="RetainedRecordCount">The number of records a completed erasure kept under a retention exception.</param>
/// <param name="OccurredAtUtc">The UTC instant of the change.</param>
public sealed record SubjectRequestAuditRecord(
    Guid Id,
    Guid CaseId,
    SubjectRequestAction Action,
    SubjectRequestStatus Status,
    string ActorId,
    int? ActiveStaffCount,
    IdentityVerificationMethod? VerificationMethod,
    SubjectRequestRefusalReason? RefusalReason,
    int? ErasedRecordCount,
    int? RetainedRecordCount,
    DateTime OccurredAtUtc) : IAuditTrailEntry;
