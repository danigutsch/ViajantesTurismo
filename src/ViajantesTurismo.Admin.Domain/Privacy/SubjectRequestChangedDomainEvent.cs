using SharedKernel.Domain;

namespace ViajantesTurismo.Admin.Domain.Privacy;

/// <summary>Records one change to a data-subject request case for the metadata-only audit.</summary>
/// <param name="AuditId">The stable identifier of the audit entry.</param>
/// <param name="CaseId">The changed case.</param>
/// <param name="Action">The audited action.</param>
/// <param name="Status">The case status after the change.</param>
/// <param name="ActorId">The authenticated opaque subject that made the change.</param>
/// <param name="ActiveStaffCount">The active staff count an erasure decision used, when it used one.</param>
/// <param name="VerificationMethod">The verification method, for an identity verification.</param>
/// <param name="RefusalReason">The retention exception, for a refused erasure.</param>
/// <param name="ErasedRecordCount">The number of records an erasure removed or anonymized, for a completed erasure.</param>
/// <param name="RetainedRecordCount">The number of records an erasure kept under a retention exception, for a completed erasure.</param>
/// <param name="OccurredAt">The UTC instant of the change.</param>
public sealed record SubjectRequestChangedDomainEvent(
    Guid AuditId,
    Guid CaseId,
    SubjectRequestAction Action,
    SubjectRequestStatus Status,
    string ActorId,
    int? ActiveStaffCount,
    IdentityVerificationMethod? VerificationMethod,
    SubjectRequestRefusalReason? RefusalReason,
    int? ErasedRecordCount,
    int? RetainedRecordCount,
    DateTimeOffset OccurredAt) : IDomainEvent;
