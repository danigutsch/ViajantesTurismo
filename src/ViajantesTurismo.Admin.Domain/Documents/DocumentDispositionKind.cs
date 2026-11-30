namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>Names a change to document disposition state that a restore must replay to stay consistent.</summary>
public enum DocumentDispositionKind
{
    /// <summary>A disposition hold was placed on a document lineage.</summary>
    HoldPlaced,

    /// <summary>A disposition hold on a document lineage was released.</summary>
    HoldReleased,

    /// <summary>The draft retention purge removed an unfinalized document revision.</summary>
    DraftRevisionPurged,

    /// <summary>An approved data-subject erasure removed an unfinalized document revision.</summary>
    DraftRevisionErased,

    /// <summary>The audit retention purge removed a document audit record.</summary>
    AuditRecordPurged,

    /// <summary>The idempotency retention purge removed a document command idempotency entry.</summary>
    IdempotencyEntryPurged,

    /// <summary>An approved data-subject erasure anonymized a customer profile.</summary>
    CustomerAnonymized,

    /// <summary>An approved data-subject erasure cleared the staff free text of a booking that names the subject.</summary>
    BookingStaffTextErased,

    /// <summary>The release of a disposition hold was requested. With one active staff member the same change also releases the hold.</summary>
    HoldReleaseProposed,

    /// <summary>A pending hold release request was withdrawn, so the hold stays in effect.</summary>
    HoldReleaseWithdrawn,

    /// <summary>An approved document revision was finalized and its artifact sealed.</summary>
    RevisionFinalized,

    /// <summary>A data-subject request case was opened.</summary>
    SubjectRequestOpened,

    /// <summary>The identity of the requester of a data-subject request case was verified.</summary>
    SubjectIdentityVerified,

    /// <summary>The access export of a data-subject request case was delivered; the first delivery completes the case.</summary>
    SubjectAccessExportDelivered,

    /// <summary>The erasure of a data-subject request case was requested and waits for its approval.</summary>
    SubjectErasureRequested,

    /// <summary>The erasure of a data-subject request case was approved and carried out.</summary>
    SubjectErasureCompleted,

    /// <summary>The erasure of a data-subject request case was approved and refused under a retention exception.</summary>
    SubjectErasureRefused,

    /// <summary>A data-subject request case was closed without fulfilment.</summary>
    SubjectRequestRejected,

    /// <summary>A finalized document revision was voided.</summary>
    RevisionVoided
}
