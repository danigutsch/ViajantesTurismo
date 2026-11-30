namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>
/// One disposition history entry as an export file states it: the recorded identifier, the kind by name, what the entry
/// acted on, when, and the opaque codes of the change. It holds no names, contact details, free text or document content.
/// The actor and the data-subject customer are opaque identifiers of people, so the file is confidential.
/// </summary>
/// <param name="Id">The recorded entry identifier.</param>
/// <param name="Kind">The name of the disposition kind.</param>
/// <param name="TargetId">The hold, record, customer, booking, revision or data-subject request case the entry acted on.</param>
/// <param name="DocumentLineageId">The document lineage, or null when the entry names none.</param>
/// <param name="OccurredAt">When the change happened, in UTC.</param>
public sealed record DocumentDispositionEntryExport(Guid Id, string Kind, Guid TargetId, Guid? DocumentLineageId, DateTimeOffset OccurredAt)
{
    /// <summary>Gets the hold basis name of a placement.</summary>
    public string? HoldBasis
    {
        get; init;
    }

    /// <summary>Gets the opaque purpose code of a placement.</summary>
    public string? PurposeCode
    {
        get; init;
    }

    /// <summary>Gets the opaque authority reference of a placement.</summary>
    public string? AuthorityReference
    {
        get; init;
    }

    /// <summary>Gets the opaque identifier of the actor who made the change.</summary>
    public string? ActorId
    {
        get; init;
    }

    /// <summary>Gets the reason code of the change.</summary>
    public string? ReasonCode
    {
        get; init;
    }

    /// <summary>Gets when a placed hold takes effect.</summary>
    public DateTimeOffset? EffectiveFrom
    {
        get; init;
    }

    /// <summary>Gets when a placed hold is due for review.</summary>
    public DateTimeOffset? ReviewDueAt
    {
        get; init;
    }

    /// <summary>Gets when a placed hold expires, if it does.</summary>
    public DateTimeOffset? ExpiresAt
    {
        get; init;
    }

    /// <summary>Gets the stored scope of a purged idempotency entry.</summary>
    public string? IdempotencyScope
    {
        get; init;
    }

    /// <summary>Gets the stored key of a purged idempotency entry, a digest of the caller key.</summary>
    public string? IdempotencyKey
    {
        get; init;
    }

    /// <summary>Gets the hold release request the entry names.</summary>
    public Guid? ReleaseRequestId
    {
        get; init;
    }

    /// <summary>Gets the active staff count the change read.</summary>
    public int? ActiveStaffCount
    {
        get; init;
    }

    /// <summary>Gets the lowercase hexadecimal SHA-256 digest of the artifact a finalization sealed.</summary>
    public string? ContentSha256
    {
        get; init;
    }

    /// <summary>Gets the Admin customer a data-subject request case is about.</summary>
    public Guid? SubjectCustomerId
    {
        get; init;
    }

    /// <summary>Gets the name of the right the subject of a data-subject request case exercises.</summary>
    public string? SubjectRequestKind
    {
        get; init;
    }

    /// <summary>Gets the name of the method that verified the requester of a data-subject request case.</summary>
    public string? VerificationMethod
    {
        get; init;
    }
}
