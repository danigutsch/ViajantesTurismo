namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>The Admin-only read model of one data-subject request case: opaque codes, actors, dates and counts only.</summary>
public sealed record GetSubjectRequestDto
{
    /// <summary>Gets the case identifier.</summary>
    public required Guid Id
    {
        get; init;
    }

    /// <summary>Gets the requested right: <c>Access</c> or <c>Erasure</c>.</summary>
    public required string Kind
    {
        get; init;
    }

    /// <summary>Gets the Admin customer the request is about.</summary>
    public required Guid SubjectCustomerId
    {
        get; init;
    }

    /// <summary>Gets the opaque reference to the restricted case record.</summary>
    public required string CaseReference
    {
        get; init;
    }

    /// <summary>Gets the status: <c>AwaitingVerification</c>, <c>Verified</c>, <c>AwaitingErasureApproval</c>, <c>Completed</c>, <c>Refused</c> or <c>Rejected</c>.</summary>
    public required string Status
    {
        get; init;
    }

    /// <summary>Gets when the company received the request.</summary>
    public required DateTimeOffset ReceivedAt
    {
        get; init;
    }

    /// <summary>Gets the opaque identifier of the actor who opened the case.</summary>
    public required string OpenedBy
    {
        get; init;
    }

    /// <summary>Gets when the case was opened.</summary>
    public required DateTimeOffset OpenedAt
    {
        get; init;
    }

    /// <summary>Gets how the identity was verified, once verified.</summary>
    public string? VerificationMethod
    {
        get; init;
    }

    /// <summary>Gets the opaque reference to the restricted verification evidence, once verified.</summary>
    public string? VerificationReference
    {
        get; init;
    }

    /// <summary>Gets the actor who verified the identity.</summary>
    public string? VerifiedBy
    {
        get; init;
    }

    /// <summary>Gets when the identity was verified.</summary>
    public DateTimeOffset? VerifiedAt
    {
        get; init;
    }

    /// <summary>Gets how many times the access export was delivered.</summary>
    public required int ExportDeliveryCount
    {
        get; init;
    }

    /// <summary>Gets when the access export was last delivered.</summary>
    public DateTimeOffset? LastExportedAt
    {
        get; init;
    }

    /// <summary>Gets the actor who requested the erasure.</summary>
    public string? ErasureRequestedBy
    {
        get; init;
    }

    /// <summary>Gets when the erasure was requested.</summary>
    public DateTimeOffset? ErasureRequestedAt
    {
        get; init;
    }

    /// <summary>Gets the active staff count read when the erasure was requested.</summary>
    public int? ErasureRequestActiveStaffCount
    {
        get; init;
    }

    /// <summary>Gets the actor who approved the erasure.</summary>
    public string? ErasureApprovedBy
    {
        get; init;
    }

    /// <summary>Gets when the erasure was approved.</summary>
    public DateTimeOffset? ErasureApprovedAt
    {
        get; init;
    }

    /// <summary>Gets the active staff count read when the erasure was approved.</summary>
    public int? ErasureApprovalActiveStaffCount
    {
        get; init;
    }

    /// <summary>Gets the retention exception that refused the approved erasure: <c>DispositionHold</c> or <c>ActiveBooking</c>.</summary>
    public string? RefusalReason
    {
        get; init;
    }

    /// <summary>Gets the number of unfinalized document revisions the erasure deleted.</summary>
    public int? ErasedDraftRevisionCount
    {
        get; init;
    }

    /// <summary>Gets the number of finalized document revisions kept as a retention exception.</summary>
    public int? RetainedFinalizedRevisionCount
    {
        get; init;
    }

    /// <summary>Gets whether the erasure anonymized the customer profile.</summary>
    public bool? CustomerAnonymized
    {
        get; init;
    }

    /// <summary>Gets the number of bookings whose notes the erasure cleared.</summary>
    public int? ErasedBookingNoteCount
    {
        get; init;
    }

    /// <summary>Gets the number of bookings whose payment and financial records were kept, restricted.</summary>
    public int? RestrictedFinancialRecordCount
    {
        get; init;
    }

    /// <summary>Gets the opaque reason code of a rejected case.</summary>
    public string? RejectionReasonCode
    {
        get; init;
    }

    /// <summary>Gets when the case was closed.</summary>
    public DateTimeOffset? ClosedAt
    {
        get; init;
    }

    /// <inheritdoc />
    public override string ToString() => "GetSubjectRequestDto [redacted]";
}
