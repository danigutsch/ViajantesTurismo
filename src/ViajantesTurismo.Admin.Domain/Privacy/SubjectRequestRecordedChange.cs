namespace ViajantesTurismo.Admin.Domain.Privacy;

/// <summary>
/// One change to a data-subject request case as the disposition history records it, so a restore replay can bring the case
/// to its recorded state. It names the case and the subject's customer and carries actors, codes and a staff count; it
/// never carries the references to the restricted case and evidence records, the receipt date or the outcome counts.
/// </summary>
/// <param name="CaseId">The changed case.</param>
/// <param name="SubjectCustomerId">The Admin customer the case is about.</param>
/// <param name="Kind">The right the subject exercises.</param>
/// <param name="Action">The change.</param>
/// <param name="ActorId">The authenticated opaque subject that made the change.</param>
/// <param name="OccurredAt">The UTC instant of the change.</param>
public sealed record SubjectRequestRecordedChange(
    Guid CaseId,
    Guid SubjectCustomerId,
    SubjectRequestKind Kind,
    SubjectRequestAction Action,
    string ActorId,
    DateTimeOffset OccurredAt)
{
    /// <summary>Gets the active staff count that an erasure request or an erasure decision read.</summary>
    public int? ActiveStaffCount
    {
        get; init;
    }

    /// <summary>Gets how the requester's identity was verified, for an identity verification.</summary>
    public IdentityVerificationMethod? VerificationMethod
    {
        get; init;
    }

    /// <summary>Gets the retention exception that refused an approved erasure.</summary>
    public SubjectRequestRefusalReason? RefusalReason
    {
        get; init;
    }

    /// <summary>Gets the opaque reason code of a rejection.</summary>
    public string? RejectionReasonCode
    {
        get; init;
    }
}
