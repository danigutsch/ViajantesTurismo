using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using JetBrains.Annotations;
using SharedKernel.Domain;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>
/// One append-only entry of the authoritative document disposition history: a hold placed or released, a hold release
/// requested or withdrawn, a document record or idempotency entry removed, a customer profile or booking staff text
/// erased for a data subject, a document revision finalized or voided, or a data-subject request case changed. Each
/// entry names what it acted on and when, and carries only opaque identifiers and codes, so a restore can replay the
/// changes made after its backup point.
/// </summary>
public sealed partial class DocumentDispositionEntry : IEntity<Guid>
{
    /// <summary>The reason code of the entries that an approved data-subject erasure writes for a profile and its bookings.</summary>
    public const string SubjectErasureReasonCode = "SubjectErasure";

    /// <summary>The reason code of the entry that the finalization of an approved document revision writes.</summary>
    public const string FinalizationReasonCode = "ApprovedRevisionFinalized";

    private const string UnknownSubjectRequestValue = "A replayed data-subject request change names an unknown value.";
    private const string UnknownVoidReason = "A replayed document void names an unknown reason.";

    private DocumentDispositionEntry(DocumentDispositionKind kind, Guid targetId, Guid? documentLineageId, DateTimeOffset occurredAt)
    {
        Id = Guid.CreateVersion7();
        Kind = kind;
        TargetId = targetId;
        DocumentLineageId = documentLineageId;
        OccurredAt = occurredAt;
    }

    /// <summary>DO NOT USE. Required by Entity Framework Core for materialization.</summary>
    [UsedImplicitly]
    private DocumentDispositionEntry()
    {
    }

    /// <summary>Gets the opaque entry identifier.</summary>
    public Guid Id
    {
        get; private init;
    }

    /// <summary>Gets which disposition change the entry records.</summary>
    public DocumentDispositionKind Kind
    {
        get; private init;
    }

    /// <summary>
    /// Gets the hold, the removed record, the customer or booking that an erasure changed, the finalized or voided
    /// revision, or the data-subject request case.
    /// </summary>
    public Guid TargetId
    {
        get; private init;
    }

    /// <summary>Gets the document lineage, or null for a removed record that named no document and for an erased customer or booking.</summary>
    public Guid? DocumentLineageId
    {
        get; private init;
    }

    /// <summary>Gets when the change happened, in UTC.</summary>
    public DateTimeOffset OccurredAt
    {
        get; private init;
    }

    /// <summary>Gets the hold basis name of a placement.</summary>
    public string? HoldBasis
    {
        get; private init;
    }

    /// <summary>Gets the opaque purpose code of a placement.</summary>
    public string? PurposeCode
    {
        get; private init;
    }

    /// <summary>Gets the opaque authority reference of a placement.</summary>
    public string? AuthorityReference
    {
        get; private init;
    }

    /// <summary>
    /// Gets the opaque actor who placed or released a hold, who requested or withdrew its release, or who changed a
    /// data-subject request case.
    /// </summary>
    public string? ActorId
    {
        get; private init;
    }

    /// <summary>
    /// Gets the opaque reason code of a release, a release request or a rejected data-subject request case, the fixed code
    /// of an erasure or a finalization, the classified reason of a void, or the retention exception that refused an erasure.
    /// </summary>
    public string? ReasonCode
    {
        get; private init;
    }

    /// <summary>Gets when a placed hold takes effect.</summary>
    public DateTimeOffset? EffectiveFrom
    {
        get; private init;
    }

    /// <summary>Gets when a placed hold is due for review.</summary>
    public DateTimeOffset? ReviewDueAt
    {
        get; private init;
    }

    /// <summary>Gets when a placed hold expires, if it does.</summary>
    public DateTimeOffset? ExpiresAt
    {
        get; private init;
    }

    /// <summary>Gets the stored scope of a purged idempotency entry.</summary>
    public string? IdempotencyScope
    {
        get; private init;
    }

    /// <summary>Gets the stored key of a purged idempotency entry, which the idempotency store keeps as a digest of the caller key.</summary>
    public string? IdempotencyKey
    {
        get; private init;
    }

    /// <summary>Gets the release request that a request, withdrawal or release entry names, or null for a release recorded without one.</summary>
    public Guid? ReleaseRequestId
    {
        get; private init;
    }

    /// <summary>
    /// Gets the active staff count read when a release was requested or, on a release entry, when it was approved, or the
    /// count an erasure request or an erasure decision of a data-subject request case read.
    /// </summary>
    public int? ActiveStaffCount
    {
        get; private init;
    }

    /// <summary>Gets the lowercase hexadecimal SHA-256 digest of the artifact that a finalization sealed.</summary>
    public string? ContentSha256
    {
        get; private init;
    }

    /// <summary>Gets the Admin customer a data-subject request case is about.</summary>
    public Guid? SubjectCustomerId
    {
        get; private init;
    }

    /// <summary>Gets the right the subject of a data-subject request case exercises.</summary>
    public string? SubjectRequestKind
    {
        get; private init;
    }

    /// <summary>Gets how the identity of the requester of a data-subject request case was verified.</summary>
    public string? VerificationMethod
    {
        get; private init;
    }

    /// <summary>
    /// Gets the order a restore replays entries in: by the time they occurred, then in the order one change writes them (a
    /// placement, a release request, a withdrawal, a release, removals, erasures and finalizations, a void, then the
    /// changes of a data-subject request case from its opening to its closing), then by identifier. A void follows the
    /// finalization of the same instant, because only a finalized revision can be voided.
    /// </summary>
    public static IComparer<DocumentDispositionEntry> ReplayOrder { get; } = Comparer<DocumentDispositionEntry>.Create(CompareForReplay);

    /// <summary>Records the placement of a hold with every field needed to re-establish it.</summary>
    /// <param name="placement">The placed hold.</param>
    /// <returns>The entry, or a validation failure.</returns>
    public static Result<DocumentDispositionEntry> HoldPlaced(DocumentHoldPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(placement);

        if (placement.HoldId == Guid.Empty ||
            placement.DocumentLineageId == Guid.Empty ||
            !IsCode(placement.Basis, DocumentDispositionLimits.MaxBasisLength) ||
            !IsCode(placement.PurposeCode) ||
            !IsCode(placement.AuthorityReference) ||
            !IsCode(placement.PlacedBy) ||
            !IsUtc(placement.PlacedAt) ||
            !IsUtc(placement.EffectiveFrom) ||
            !IsUtc(placement.ReviewDueAt) ||
            (placement.ExpiresAt is { } expiresAt && !IsUtc(expiresAt)))
        {
            return Invalid();
        }

        return Result.Ok(new DocumentDispositionEntry(DocumentDispositionKind.HoldPlaced, placement.HoldId, placement.DocumentLineageId, placement.PlacedAt)
        {
            HoldBasis = placement.Basis,
            PurposeCode = placement.PurposeCode,
            AuthorityReference = placement.AuthorityReference,
            ActorId = placement.PlacedBy,
            EffectiveFrom = placement.EffectiveFrom,
            ReviewDueAt = placement.ReviewDueAt,
            ExpiresAt = placement.ExpiresAt,
        });
    }

    /// <summary>Records the release of a hold.</summary>
    /// <param name="holdId">The released hold.</param>
    /// <param name="documentLineageId">The lineage the hold restrained.</param>
    /// <param name="releasedBy">The opaque releasing actor.</param>
    /// <param name="reasonCode">The opaque release reason code.</param>
    /// <param name="releasedAt">When the hold was released, in UTC.</param>
    /// <returns>The entry, or a validation failure.</returns>
    public static Result<DocumentDispositionEntry> HoldReleased(
        Guid holdId,
        Guid documentLineageId,
        string releasedBy,
        string reasonCode,
        DateTimeOffset releasedAt)
    {
        if (!IsRelease(holdId, documentLineageId, releasedBy, reasonCode, releasedAt))
        {
            return Invalid();
        }

        return Result.Ok(new DocumentDispositionEntry(DocumentDispositionKind.HoldReleased, holdId, documentLineageId, releasedAt)
        {
            ActorId = releasedBy,
            ReasonCode = reasonCode,
        });
    }

    /// <summary>
    /// Records the release of a hold that a release request decided, with the request and the active staff count the
    /// approval read, so a restore replay can decide the same request.
    /// </summary>
    /// <param name="holdId">The released hold.</param>
    /// <param name="documentLineageId">The lineage the hold restrained.</param>
    /// <param name="releasedBy">The opaque approving actor.</param>
    /// <param name="reasonCode">The opaque release reason code.</param>
    /// <param name="releasedAt">When the hold was released, in UTC.</param>
    /// <param name="releaseRequestId">The approved release request.</param>
    /// <param name="approvalActiveStaffCount">The active staff count read when the release was approved.</param>
    /// <returns>The entry, or a validation failure.</returns>
    public static Result<DocumentDispositionEntry> HoldReleased(
        Guid holdId,
        Guid documentLineageId,
        string releasedBy,
        string reasonCode,
        DateTimeOffset releasedAt,
        Guid releaseRequestId,
        int approvalActiveStaffCount)
    {
        if (!IsRelease(holdId, documentLineageId, releasedBy, reasonCode, releasedAt) || releaseRequestId == Guid.Empty || approvalActiveStaffCount < 0)
        {
            return Invalid();
        }

        return Result.Ok(new DocumentDispositionEntry(DocumentDispositionKind.HoldReleased, holdId, documentLineageId, releasedAt)
        {
            ActorId = releasedBy,
            ReasonCode = reasonCode,
            ReleaseRequestId = releaseRequestId,
            ActiveStaffCount = approvalActiveStaffCount,
        });
    }

    /// <summary>Records a hold release request with every field needed to make it pending again.</summary>
    /// <param name="proposal">The requested release.</param>
    /// <returns>The entry, or a validation failure.</returns>
    public static Result<DocumentDispositionEntry> HoldReleaseProposed(DocumentHoldReleaseProposal proposal)
    {
        ArgumentNullException.ThrowIfNull(proposal);

        if (proposal.RequestId == Guid.Empty ||
            proposal.HoldId == Guid.Empty ||
            proposal.DocumentLineageId == Guid.Empty ||
            !IsCode(proposal.ProposedBy) ||
            !IsCode(proposal.ReasonCode) ||
            !IsUtc(proposal.ProposedAt) ||
            proposal.ActiveStaffCount < 0)
        {
            return Invalid();
        }

        return Result.Ok(new DocumentDispositionEntry(
            DocumentDispositionKind.HoldReleaseProposed, proposal.HoldId, proposal.DocumentLineageId, proposal.ProposedAt)
        {
            ActorId = proposal.ProposedBy,
            ReasonCode = proposal.ReasonCode,
            ReleaseRequestId = proposal.RequestId,
            ActiveStaffCount = proposal.ActiveStaffCount,
        });
    }

    /// <summary>Records that a pending hold release request was withdrawn.</summary>
    /// <param name="holdId">The hold that stays in effect.</param>
    /// <param name="documentLineageId">The lineage the hold restrains.</param>
    /// <param name="releaseRequestId">The withdrawn release request.</param>
    /// <param name="withdrawnBy">The opaque withdrawing actor.</param>
    /// <param name="withdrawnAt">When the request was withdrawn, in UTC.</param>
    /// <returns>The entry, or a validation failure.</returns>
    public static Result<DocumentDispositionEntry> HoldReleaseWithdrawn(
        Guid holdId,
        Guid documentLineageId,
        Guid releaseRequestId,
        string withdrawnBy,
        DateTimeOffset withdrawnAt)
    {
        if (holdId == Guid.Empty || documentLineageId == Guid.Empty || releaseRequestId == Guid.Empty || !IsCode(withdrawnBy) || !IsUtc(withdrawnAt))
        {
            return Invalid();
        }

        return Result.Ok(new DocumentDispositionEntry(DocumentDispositionKind.HoldReleaseWithdrawn, holdId, documentLineageId, withdrawnAt)
        {
            ActorId = withdrawnBy,
            ReleaseRequestId = releaseRequestId,
        });
    }

    /// <summary>Records that the draft retention purge removed an unfinalized revision.</summary>
    /// <param name="revisionId">The removed revision.</param>
    /// <param name="documentLineageId">Its lineage.</param>
    /// <param name="purgedAt">When the purge ran, in UTC.</param>
    /// <returns>The entry, or a validation failure.</returns>
    public static Result<DocumentDispositionEntry> DraftRevisionPurged(Guid revisionId, Guid documentLineageId, DateTimeOffset purgedAt) =>
        DraftRevisionRemoved(DocumentDispositionKind.DraftRevisionPurged, revisionId, documentLineageId, purgedAt);

    /// <summary>Records that an approved data-subject erasure removed an unfinalized revision.</summary>
    /// <param name="revisionId">The removed revision.</param>
    /// <param name="documentLineageId">Its lineage.</param>
    /// <param name="erasedAt">When the erasure ran, in UTC.</param>
    /// <returns>The entry, or a validation failure.</returns>
    public static Result<DocumentDispositionEntry> DraftRevisionErased(Guid revisionId, Guid documentLineageId, DateTimeOffset erasedAt) =>
        DraftRevisionRemoved(DocumentDispositionKind.DraftRevisionErased, revisionId, documentLineageId, erasedAt);

    /// <summary>Records that the audit retention purge removed a document audit record.</summary>
    /// <param name="recordId">The removed audit record.</param>
    /// <param name="documentLineageId">The lineage stamped on the record, or null when it named no document.</param>
    /// <param name="purgedAt">When the purge ran, in UTC.</param>
    /// <returns>The entry, or a validation failure.</returns>
    public static Result<DocumentDispositionEntry> AuditRecordPurged(Guid recordId, Guid? documentLineageId, DateTimeOffset purgedAt)
    {
        if (recordId == Guid.Empty || !IsUtc(purgedAt))
        {
            return Invalid();
        }

        return Result.Ok(new DocumentDispositionEntry(DocumentDispositionKind.AuditRecordPurged, recordId, documentLineageId, purgedAt));
    }

    /// <summary>
    /// Records that the idempotency retention purge removed a document command idempotency entry. An idempotency entry has
    /// no identifier of its own, so the target is a name-based identifier derived from its stored scope and key.
    /// </summary>
    /// <param name="scope">The stored scope of the removed entry.</param>
    /// <param name="key">The stored key of the removed entry.</param>
    /// <param name="documentLineageId">The lineage that owned the entry, or null when it recorded no owner.</param>
    /// <param name="purgedAt">When the purge ran, in UTC.</param>
    /// <returns>The entry, or a validation failure.</returns>
    public static Result<DocumentDispositionEntry> IdempotencyEntryPurged(string scope, string key, Guid? documentLineageId, DateTimeOffset purgedAt)
    {
        if (!IsCode(scope, DocumentDispositionLimits.MaxIdempotencyScopeLength) ||
            !IsCode(key, DocumentDispositionLimits.MaxIdempotencyKeyLength) ||
            documentLineageId == Guid.Empty ||
            !IsUtc(purgedAt))
        {
            return Invalid();
        }

        return Result.Ok(new DocumentDispositionEntry(
            DocumentDispositionKind.IdempotencyEntryPurged, NameIdempotencyEntry(scope, key), documentLineageId, purgedAt)
        {
            IdempotencyScope = scope,
            IdempotencyKey = key,
        });
    }

    /// <summary>Records that an approved data-subject erasure anonymized a customer profile. The entry names the customer only.</summary>
    /// <param name="customerId">The anonymized customer.</param>
    /// <param name="anonymizedAt">The anonymization instant the profile records, in UTC.</param>
    /// <returns>The entry, or a validation failure.</returns>
    public static Result<DocumentDispositionEntry> CustomerAnonymized(Guid customerId, DateTimeOffset anonymizedAt) =>
        SubjectErased(DocumentDispositionKind.CustomerAnonymized, customerId, anonymizedAt);

    /// <summary>
    /// Records that an approved data-subject erasure covered the staff free text of a booking that names the subject: its notes
    /// and the reason of its discount. The entry names the booking only.
    /// </summary>
    /// <param name="bookingId">The booking.</param>
    /// <param name="erasedAt">When the erasure ran, in UTC.</param>
    /// <returns>The entry, or a validation failure.</returns>
    public static Result<DocumentDispositionEntry> BookingStaffTextErased(Guid bookingId, DateTimeOffset erasedAt) =>
        SubjectErased(DocumentDispositionKind.BookingStaffTextErased, bookingId, erasedAt);

    /// <summary>
    /// Records that an approved revision was finalized: the revision, its lineage, the digest of the sealed artifact and a
    /// fixed reason code. The entry holds no document content.
    /// </summary>
    /// <param name="finalization">The finalization.</param>
    /// <returns>The entry, or a validation failure.</returns>
    public static Result<DocumentDispositionEntry> RevisionFinalized(DocumentFinalizationRecord finalization)
    {
        ArgumentNullException.ThrowIfNull(finalization);

        if (finalization.RevisionId == Guid.Empty ||
            finalization.DocumentLineageId == Guid.Empty ||
            !IsSha256(finalization.ContentSha256) ||
            !IsUtc(finalization.FinalizedAt))
        {
            return Invalid();
        }

        return Result.Ok(new DocumentDispositionEntry(
            DocumentDispositionKind.RevisionFinalized, finalization.RevisionId, finalization.DocumentLineageId, finalization.FinalizedAt)
        {
            ReasonCode = FinalizationReasonCode,
            ContentSha256 = finalization.ContentSha256,
        });
    }

    /// <summary>
    /// Records that a finalized revision was voided: the revision, its lineage, the classified reason and the time. The
    /// entry holds no document content, no actor and no personal data.
    /// </summary>
    /// <param name="voided">The void.</param>
    /// <returns>The entry, or a validation failure.</returns>
    public static Result<DocumentDispositionEntry> RevisionVoided(DocumentVoidRecord voided)
    {
        ArgumentNullException.ThrowIfNull(voided);

        if (voided.RevisionId == Guid.Empty ||
            voided.DocumentLineageId == Guid.Empty ||
            !Enum.IsDefined(voided.Reason) ||
            !IsUtc(voided.VoidedAt))
        {
            return Invalid();
        }

        return Result.Ok(new DocumentDispositionEntry(
            DocumentDispositionKind.RevisionVoided, voided.RevisionId, voided.DocumentLineageId, voided.VoidedAt)
        {
            ReasonCode = voided.Reason.ToString(),
        });
    }

    /// <summary>
    /// Records a change to a data-subject request case: the case, the subject's customer, the right exercised, the actor and
    /// the time, and the staff count, verification method, refusal reason or rejection reason code of the change. The entry
    /// holds no reference to the restricted case or evidence record and no personal data besides the customer identifier.
    /// </summary>
    /// <param name="change">The change.</param>
    /// <returns>The entry, or a validation failure.</returns>
    public static Result<DocumentDispositionEntry> SubjectRequestChanged(SubjectRequestRecordedChange change)
    {
        ArgumentNullException.ThrowIfNull(change);

        if (KindOf(change.Action) is not { } kind ||
            change.CaseId == Guid.Empty ||
            change.SubjectCustomerId == Guid.Empty ||
            !Enum.IsDefined(change.Kind) ||
            !IsCode(change.ActorId) ||
            !IsUtc(change.OccurredAt) ||
            change.ActiveStaffCount < 0 ||
            (change.VerificationMethod is { } method && !Enum.IsDefined(method)) ||
            (change.RefusalReason is { } refusal && !Enum.IsDefined(refusal)) ||
            (change.RejectionReasonCode is { } rejection && !IsCode(rejection)) ||
            !CarriesItsDetail(change))
        {
            return Invalid();
        }

        return Result.Ok(new DocumentDispositionEntry(kind, change.CaseId, null, change.OccurredAt)
        {
            SubjectCustomerId = change.SubjectCustomerId,
            SubjectRequestKind = change.Kind.ToString(),
            ActorId = change.ActorId,
            ActiveStaffCount = change.ActiveStaffCount,
            VerificationMethod = change.VerificationMethod?.ToString(),
            ReasonCode = change.RefusalReason?.ToString() ?? change.RejectionReasonCode,
        });
    }

    /// <summary>Applies the recorded change to a restored database through <paramref name="target" />.</summary>
    /// <param name="target">The restored database's replay operations.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>What the replay changed.</returns>
    public async Task<DocumentReplayOutcome> ApplyTo(IDocumentRestoreReplayTarget target, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(target);

        return Kind switch
        {
            DocumentDispositionKind.HoldPlaced => await target.RestoreHold(ToPlacement(), ct).ConfigureAwait(false),
            DocumentDispositionKind.HoldReleased => await ReplayRelease(target, ct).ConfigureAwait(false),
            DocumentDispositionKind.HoldReleaseProposed => await target.RestoreHoldReleaseRequest(ToProposal(), ct).ConfigureAwait(false),
            DocumentDispositionKind.HoldReleaseWithdrawn => await target.WithdrawHoldReleaseRequest(ReleaseRequestId!.Value, ct).ConfigureAwait(false),
            DocumentDispositionKind.DraftRevisionPurged or DocumentDispositionKind.DraftRevisionErased => await target.RemoveDraftRevision(TargetId, ct).ConfigureAwait(false),
            DocumentDispositionKind.AuditRecordPurged => await target.RemoveAuditRecord(TargetId, ct).ConfigureAwait(false),
            DocumentDispositionKind.IdempotencyEntryPurged => await target.RemoveIdempotencyEntry(IdempotencyScope!, IdempotencyKey!, ct).ConfigureAwait(false),
            DocumentDispositionKind.CustomerAnonymized => await target.AnonymizeCustomer(TargetId, OccurredAt, ct).ConfigureAwait(false),
            DocumentDispositionKind.BookingStaffTextErased => await target.EraseBookingStaffText(TargetId, ct).ConfigureAwait(false),
            DocumentDispositionKind.RevisionFinalized => await target.RestoreFinalization(
                new DocumentFinalizationRecord(TargetId, DocumentLineageId!.Value, ContentSha256!, OccurredAt), ct).ConfigureAwait(false),
            DocumentDispositionKind.RevisionVoided => await target.RestoreVoid(
                new DocumentVoidRecord(TargetId, DocumentLineageId!.Value, Parse<DocumentVoidReason>(ReasonCode, UnknownVoidReason), OccurredAt), ct).ConfigureAwait(false),
            DocumentDispositionKind.SubjectRequestOpened
                or DocumentDispositionKind.SubjectIdentityVerified
                or DocumentDispositionKind.SubjectAccessExportDelivered
                or DocumentDispositionKind.SubjectErasureRequested
                or DocumentDispositionKind.SubjectErasureCompleted
                or DocumentDispositionKind.SubjectErasureRefused
                or DocumentDispositionKind.SubjectRequestRejected => await target.RestoreSubjectRequestChange(ToSubjectRequestChange(), ct).ConfigureAwait(false),
            _ => throw new InvalidOperationException("The disposition history entry has an unknown kind."),
        };
    }

    // A release entry that names its request also decides that request, so the restore keeps the approval the source recorded.
    private async Task<DocumentReplayOutcome> ReplayRelease(IDocumentRestoreReplayTarget target, CancellationToken ct)
    {
        var released = await target.ReleaseHold(TargetId, ActorId!, ReasonCode!, OccurredAt, ct).ConfigureAwait(false);
        if (released == DocumentReplayOutcome.Missing || ReleaseRequestId is not { } requestId || ActiveStaffCount is not { } staffCount)
        {
            return released;
        }

        var decided = await target.ApproveHoldReleaseRequest(requestId, ActorId!, OccurredAt, staffCount, ct).ConfigureAwait(false);
        return decided == DocumentReplayOutcome.AlreadyApplied ? released : decided;
    }

    private DocumentHoldReleaseProposal ToProposal() => new(
        ReleaseRequestId!.Value,
        TargetId,
        DocumentLineageId!.Value,
        ActorId!,
        ReasonCode!,
        OccurredAt,
        ActiveStaffCount!.Value);

    private static int CompareForReplay(DocumentDispositionEntry? first, DocumentDispositionEntry? second)
    {
        if (first is null || second is null)
        {
            return (first is null ? 0 : 1) - (second is null ? 0 : 1);
        }

        var byTime = first.OccurredAt.CompareTo(second.OccurredAt);
        if (byTime != 0)
        {
            return byTime;
        }

        var byStep = StepOf(first.Kind).CompareTo(StepOf(second.Kind));
        return byStep != 0 ? byStep : first.Id.CompareTo(second.Id);
    }

    // The position of a kind among the entries one change can write at the same instant.
    private static int StepOf(DocumentDispositionKind kind) => kind switch
    {
        DocumentDispositionKind.HoldPlaced => 0,
        DocumentDispositionKind.HoldReleaseProposed => 1,
        DocumentDispositionKind.HoldReleaseWithdrawn => 2,
        DocumentDispositionKind.HoldReleased => 3,
        DocumentDispositionKind.RevisionVoided => 5,
        DocumentDispositionKind.SubjectRequestOpened => 6,
        DocumentDispositionKind.SubjectIdentityVerified => 7,
        DocumentDispositionKind.SubjectAccessExportDelivered => 8,
        DocumentDispositionKind.SubjectErasureRequested => 9,
        DocumentDispositionKind.SubjectErasureCompleted or DocumentDispositionKind.SubjectErasureRefused => 10,
        DocumentDispositionKind.SubjectRequestRejected => 11,
        _ => 4,
    };

    private static DocumentDispositionKind? KindOf(SubjectRequestAction action) => action switch
    {
        SubjectRequestAction.Opened => DocumentDispositionKind.SubjectRequestOpened,
        SubjectRequestAction.IdentityVerified => DocumentDispositionKind.SubjectIdentityVerified,
        SubjectRequestAction.ExportDelivered => DocumentDispositionKind.SubjectAccessExportDelivered,
        SubjectRequestAction.ErasureRequested => DocumentDispositionKind.SubjectErasureRequested,
        SubjectRequestAction.ErasureCompleted => DocumentDispositionKind.SubjectErasureCompleted,
        SubjectRequestAction.ErasureRefused => DocumentDispositionKind.SubjectErasureRefused,
        SubjectRequestAction.Rejected => DocumentDispositionKind.SubjectRequestRejected,
        _ => null,
    };

    // Each change carries the detail a replay needs to apply it: the method of a verification, the staff count of an
    // erasure request or decision, the retention exception of a refusal and the reason code of a rejection.
    private static bool CarriesItsDetail(SubjectRequestRecordedChange change) => change.Action switch
    {
        SubjectRequestAction.IdentityVerified => change.VerificationMethod is not null,
        SubjectRequestAction.ErasureRequested or SubjectRequestAction.ErasureCompleted => change.ActiveStaffCount is not null,
        SubjectRequestAction.ErasureRefused => change.ActiveStaffCount is not null && change.RefusalReason is not null,
        SubjectRequestAction.Rejected => change.RejectionReasonCode is not null,
        _ => true,
    };

    // The entry was valid when it was recorded; a value this build cannot read means the history is not this application's.
    private SubjectRequestRecordedChange ToSubjectRequestChange()
    {
        var action = Kind switch
        {
            DocumentDispositionKind.SubjectRequestOpened => SubjectRequestAction.Opened,
            DocumentDispositionKind.SubjectIdentityVerified => SubjectRequestAction.IdentityVerified,
            DocumentDispositionKind.SubjectAccessExportDelivered => SubjectRequestAction.ExportDelivered,
            DocumentDispositionKind.SubjectErasureRequested => SubjectRequestAction.ErasureRequested,
            DocumentDispositionKind.SubjectErasureCompleted => SubjectRequestAction.ErasureCompleted,
            DocumentDispositionKind.SubjectErasureRefused => SubjectRequestAction.ErasureRefused,
            _ => SubjectRequestAction.Rejected,
        };
        var refused = action == SubjectRequestAction.ErasureRefused;
        return new SubjectRequestRecordedChange(
            TargetId, SubjectCustomerId!.Value, Parse<SubjectRequestKind>(SubjectRequestKind, UnknownSubjectRequestValue), action, ActorId!, OccurredAt)
        {
            ActiveStaffCount = ActiveStaffCount,
            VerificationMethod = VerificationMethod is null ? null : Parse<IdentityVerificationMethod>(VerificationMethod, UnknownSubjectRequestValue),
            RefusalReason = refused ? Parse<SubjectRequestRefusalReason>(ReasonCode, UnknownSubjectRequestValue) : null,
            RejectionReasonCode = action == SubjectRequestAction.Rejected ? ReasonCode : null,
        };
    }

    private static TEnum Parse<TEnum>(string? name, string failure)
        where TEnum : struct, Enum =>
        Enum.TryParse<TEnum>(name, ignoreCase: false, out var value) && Enum.IsDefined(value) && !int.TryParse(name, CultureInfo.InvariantCulture, out _)
            ? value
            : throw new InvalidOperationException(failure);

    private DocumentHoldPlacement ToPlacement() => new(
        TargetId,
        DocumentLineageId!.Value,
        HoldBasis!,
        PurposeCode!,
        AuthorityReference!,
        ActorId!,
        OccurredAt,
        EffectiveFrom!.Value,
        ReviewDueAt!.Value,
        ExpiresAt);

    private static Result<DocumentDispositionEntry> DraftRevisionRemoved(
        DocumentDispositionKind kind,
        Guid revisionId,
        Guid documentLineageId,
        DateTimeOffset removedAt)
    {
        if (revisionId == Guid.Empty || documentLineageId == Guid.Empty || !IsUtc(removedAt))
        {
            return Invalid();
        }

        return Result.Ok(new DocumentDispositionEntry(kind, revisionId, documentLineageId, removedAt));
    }

    private static Result<DocumentDispositionEntry> SubjectErased(DocumentDispositionKind kind, Guid targetId, DateTimeOffset erasedAt)
    {
        if (targetId == Guid.Empty || !IsUtc(erasedAt))
        {
            return Invalid();
        }

        return Result.Ok(new DocumentDispositionEntry(kind, targetId, null, erasedAt)
        {
            ReasonCode = SubjectErasureReasonCode,
        });
    }

    // A version 8 (RFC 9562) identifier from the SHA-256 of the length-framed scope and key, so the same removed entry
    // always names the same target.
    private static Guid NameIdempotencyEntry(string scope, string key)
    {
        var name = string.Create(CultureInfo.InvariantCulture, $"{scope.Length}:{scope}:{key}");
        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
        _ = SHA256.HashData(Encoding.UTF8.GetBytes(name), hash);
        hash[6] = (byte)((hash[6] & 0x0F) | 0x80);
        hash[8] = (byte)((hash[8] & 0x3F) | 0x80);
        return new Guid(hash[..16], bigEndian: true);
    }

    private static bool IsCode(string? value, int maxLength = DocumentDispositionLimits.MaxCodeLength) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= maxLength;

    private static bool IsUtc(DateTimeOffset value) => value.Offset == TimeSpan.Zero;

    private static bool IsSha256(string? value) =>
        value is { Length: DocumentDispositionLimits.ContentSha256Length } && value.All(character => character is (>= '0' and <= '9') or (>= 'a' and <= 'f'));

    private static bool IsRelease(Guid holdId, Guid documentLineageId, string releasedBy, string reasonCode, DateTimeOffset releasedAt) =>
        holdId != Guid.Empty && documentLineageId != Guid.Empty && IsCode(releasedBy) && IsCode(reasonCode) && IsUtc(releasedAt);

    private static Result<DocumentDispositionEntry> Invalid() =>
        DocumentDispositionHistoryErrors.InvalidEntry().ConvertError<DocumentDispositionEntry>();
}
