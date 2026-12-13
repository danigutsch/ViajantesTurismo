using SharedKernel.Domain;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Domain.Privacy;

/// <summary>
/// A restricted case for one data-subject request about an Admin customer. Staff verify the requester's identity before
/// any export or erasure, and every change is audited without the case reference, evidence or personal data. An erasure
/// follows the company's staffing: with one active staff member the sole Admin approves it alone; with two or more a
/// different active member must approve it.
/// </summary>
public sealed class SubjectRequestCase : IAggregateRoot<Guid>
{
    private readonly List<IDomainEvent> _events = [];
    private readonly List<SubjectRequestRecordedChange> _unrecordedChanges = [];

    private SubjectRequestCase(
        Guid id,
        SubjectRequestKind kind,
        Guid subjectCustomerId,
        string caseReference,
        DateTimeOffset receivedAt,
        string openedBy,
        DateTimeOffset openedAt,
        SubjectRequestStatus status)
    {
        Id = id;
        Kind = kind;
        SubjectCustomerId = subjectCustomerId;
        CaseReference = caseReference;
        ReceivedAt = receivedAt;
        OpenedBy = openedBy;
        OpenedAt = openedAt;
        Status = status;
    }

    /// <summary>Gets the case identifier.</summary>
    public Guid Id
    {
        get; private init;
    }

    /// <summary>Version of the case, which every stored change raises.</summary>
    /// <remarks>The save raises it, so a method of the case never does.</remarks>
    public long Version { get; private set; } = 1;

    /// <summary>Gets the right the subject exercises.</summary>
    public SubjectRequestKind Kind
    {
        get; private init;
    }

    /// <summary>Gets the Admin customer the request is about, which is the approved subject linkage.</summary>
    public Guid SubjectCustomerId
    {
        get; private init;
    }

    /// <summary>Gets the opaque reference to the restricted case record that holds the request itself.</summary>
    public string CaseReference
    {
        get; private init;
    }

    /// <summary>Gets when the company received the request.</summary>
    public DateTimeOffset ReceivedAt
    {
        get; private init;
    }

    /// <summary>Gets the authenticated actor who opened the case.</summary>
    public string OpenedBy
    {
        get; private init;
    }

    /// <summary>Gets when the case was opened.</summary>
    public DateTimeOffset OpenedAt
    {
        get; private init;
    }

    /// <summary>Gets the current status.</summary>
    public SubjectRequestStatus Status
    {
        get; private set;
    }

    /// <summary>Gets how the requester's identity was verified.</summary>
    public IdentityVerificationMethod? VerificationMethod
    {
        get; private set;
    }

    /// <summary>Gets the opaque reference to the restricted verification evidence; the evidence itself is never stored.</summary>
    public string? VerificationReference
    {
        get; private set;
    }

    /// <summary>Gets the actor who verified the identity.</summary>
    public string? VerifiedBy
    {
        get; private set;
    }

    /// <summary>Gets when the identity was verified.</summary>
    public DateTimeOffset? VerifiedAt
    {
        get; private set;
    }

    /// <summary>Gets how many times the access export was delivered.</summary>
    public int ExportDeliveryCount
    {
        get; private set;
    }

    /// <summary>Gets when the access export was last delivered.</summary>
    public DateTimeOffset? LastExportedAt
    {
        get; private set;
    }

    /// <summary>Gets the actor who requested the erasure.</summary>
    public string? ErasureRequestedBy
    {
        get; private set;
    }

    /// <summary>Gets when the erasure was requested.</summary>
    public DateTimeOffset? ErasureRequestedAt
    {
        get; private set;
    }

    /// <summary>Gets the active staff count read when the erasure was requested.</summary>
    public int? ErasureRequestActiveStaffCount
    {
        get; private set;
    }

    /// <summary>Gets the actor who approved the erasure.</summary>
    public string? ErasureApprovedBy
    {
        get; private set;
    }

    /// <summary>Gets when the erasure was approved.</summary>
    public DateTimeOffset? ErasureApprovedAt
    {
        get; private set;
    }

    /// <summary>Gets the active staff count read when the erasure was approved.</summary>
    public int? ErasureApprovalActiveStaffCount
    {
        get; private set;
    }

    /// <summary>Gets the retention exception that refused the approved erasure.</summary>
    public SubjectRequestRefusalReason? RefusalReason
    {
        get; private set;
    }

    /// <summary>Gets the number of unfinalized document revisions the erasure deleted.</summary>
    public int? ErasedDraftRevisionCount
    {
        get; private set;
    }

    /// <summary>Gets the number of finalized document revisions the erasure kept as a retention exception.</summary>
    public int? RetainedFinalizedRevisionCount
    {
        get; private set;
    }

    /// <summary>Gets whether the erasure anonymized the customer profile.</summary>
    public bool? CustomerAnonymized
    {
        get; private set;
    }

    /// <summary>Gets the number of bookings whose notes the erasure cleared.</summary>
    public int? ErasedBookingNoteCount
    {
        get; private set;
    }

    /// <summary>Gets the number of bookings whose payment and financial records the erasure kept, restricted.</summary>
    public int? RestrictedFinancialRecordCount
    {
        get; private set;
    }

    /// <summary>Gets the opaque reason code of a rejected case.</summary>
    public string? RejectionReasonCode
    {
        get; private set;
    }

    /// <summary>Gets the actor who closed the case, when it is closed.</summary>
    public string? ClosedBy
    {
        get; private set;
    }

    /// <summary>Gets when the case was closed.</summary>
    public DateTimeOffset? ClosedAt
    {
        get; private set;
    }

    /// <summary>Gets whether the case reached a final status and accepts no further change, except a repeated export.</summary>
    public bool IsClosed => Status is SubjectRequestStatus.Completed or SubjectRequestStatus.Refused or SubjectRequestStatus.Rejected;

    /// <summary>Opens a case that awaits identity verification.</summary>
    /// <param name="id">The client-generated case identifier.</param>
    /// <param name="kind">The right the subject exercises.</param>
    /// <param name="subjectCustomerId">The Admin customer the request is about.</param>
    /// <param name="caseReference">The opaque reference to the restricted case record.</param>
    /// <param name="receivedAt">When the company received the request.</param>
    /// <param name="actorId">The authenticated actor.</param>
    /// <param name="at">The UTC instant of the change.</param>
    /// <returns>The open case, or a validation failure that never echoes a value.</returns>
    public static Result<SubjectRequestCase> Open(
        Guid id,
        SubjectRequestKind kind,
        Guid subjectCustomerId,
        string caseReference,
        DateTimeOffset receivedAt,
        string actorId,
        DateTimeOffset at)
    {
        if (id == Guid.Empty)
        {
            return SubjectRequestErrors.Invalid("id").ConvertError<SubjectRequestCase>();
        }

        if (!Enum.IsDefined(kind))
        {
            return SubjectRequestErrors.Invalid("kind").ConvertError<SubjectRequestCase>();
        }

        if (subjectCustomerId == Guid.Empty)
        {
            return SubjectRequestErrors.Invalid("subjectCustomerId").ConvertError<SubjectRequestCase>();
        }

        if (!IsOpaqueCode(caseReference))
        {
            return SubjectRequestErrors.Invalid("caseReference").ConvertError<SubjectRequestCase>();
        }

        if (!ValidActor(actorId) || !Utc(at))
        {
            return SubjectRequestErrors.Invalid("actor").ConvertError<SubjectRequestCase>();
        }

        if (!Utc(receivedAt) || receivedAt > at)
        {
            return SubjectRequestErrors.Invalid("receivedAt").ConvertError<SubjectRequestCase>();
        }

        var subjectCase = new SubjectRequestCase(
            id, kind, subjectCustomerId, caseReference, receivedAt, actorId, at, SubjectRequestStatus.AwaitingVerification);
        subjectCase.Raise(SubjectRequestAction.Opened, actorId, at);
        return Result.Ok(subjectCase);
    }

    /// <summary>
    /// Returns the reference a case shows when a restore replay opened it from the disposition history, which does not hold
    /// the reference to the restricted case record. It names the case, so staff can find the restricted record by it.
    /// </summary>
    /// <param name="caseId">The case.</param>
    /// <returns>The placeholder reference.</returns>
    public static string RestoredCaseReference(Guid caseId) => $"restored:{caseId:N}";

    /// <summary>
    /// Opens a case again as the disposition history records its opening, on a restore that lacks it. The reference is the
    /// <see cref="RestoredCaseReference" /> placeholder and the receipt date is the opening instant, because the history holds
    /// neither. Nothing is audited: the source of record audited the opening.
    /// </summary>
    /// <param name="change">The recorded opening.</param>
    /// <returns>The case awaiting verification, or a validation failure that never echoes a value.</returns>
    public static Result<SubjectRequestCase> RestoreOpened(SubjectRequestRecordedChange change)
    {
        ArgumentNullException.ThrowIfNull(change);

        if (change.Action != SubjectRequestAction.Opened || change.CaseId == Guid.Empty || change.SubjectCustomerId == Guid.Empty
            || !Enum.IsDefined(change.Kind) || !ValidActor(change.ActorId) || !Utc(change.OccurredAt))
        {
            return SubjectRequestErrors.Invalid("change").ConvertError<SubjectRequestCase>();
        }

        return Result.Ok(new SubjectRequestCase(
            change.CaseId,
            change.Kind,
            change.SubjectCustomerId,
            RestoredCaseReference(change.CaseId),
            change.OccurredAt,
            change.ActorId,
            change.OccurredAt,
            SubjectRequestStatus.AwaitingVerification));
    }

    /// <summary>Returns whether a value is an opaque code: ASCII letters, digits and <c>. _ : -</c>, at most <see cref="SubjectRequestLimits.MaxCodeLength" /> long.</summary>
    /// <param name="value">The submitted value.</param>
    /// <returns><see langword="true" /> when the value is an opaque code.</returns>
    public static bool IsOpaqueCode(string? value) =>
        !string.IsNullOrEmpty(value) && value.Length <= SubjectRequestLimits.MaxCodeLength
        && value.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or ':' or '-');

    /// <summary>Records how the requester's identity was verified, keeping only an opaque reference to the evidence.</summary>
    /// <param name="method">The verification method.</param>
    /// <param name="verificationReference">The opaque reference to the restricted evidence record.</param>
    /// <param name="actorId">The authenticated actor.</param>
    /// <param name="at">The UTC instant of the change.</param>
    /// <returns>Success, a validation failure, or a conflict when the case is not awaiting verification.</returns>
    public Result VerifyIdentity(IdentityVerificationMethod method, string verificationReference, string actorId, DateTimeOffset at)
    {
        if (!Enum.IsDefined(method))
        {
            return SubjectRequestErrors.Invalid("method");
        }

        if (!IsOpaqueCode(verificationReference))
        {
            return SubjectRequestErrors.Invalid("verificationReference");
        }

        var invalidActor = ValidateActor(actorId, at);
        if (invalidActor.IsFailure)
        {
            return invalidActor;
        }

        if (Status != SubjectRequestStatus.AwaitingVerification)
        {
            return SubjectRequestErrors.StateConflict();
        }

        VerificationMethod = method;
        VerificationReference = verificationReference;
        VerifiedBy = actorId;
        VerifiedAt = at;
        Status = SubjectRequestStatus.Verified;
        Raise(SubjectRequestAction.IdentityVerified, actorId, at, verificationMethod: method);
        return Result.Ok();
    }

    /// <summary>Closes an unfulfilled case, for example when the identity cannot be verified.</summary>
    /// <param name="reasonCode">The opaque reason code.</param>
    /// <param name="actorId">The authenticated actor.</param>
    /// <param name="at">The UTC instant of the change.</param>
    /// <returns>Success, a validation failure, or a conflict when the case is already closed.</returns>
    public Result Reject(string reasonCode, string actorId, DateTimeOffset at)
    {
        if (!IsOpaqueCode(reasonCode))
        {
            return SubjectRequestErrors.Invalid("reasonCode");
        }

        var invalidActor = ValidateActor(actorId, at);
        if (invalidActor.IsFailure)
        {
            return invalidActor;
        }

        if (IsClosed)
        {
            return SubjectRequestErrors.StateConflict();
        }

        RejectionReasonCode = reasonCode;
        Close(SubjectRequestStatus.Rejected, actorId, at);
        Raise(SubjectRequestAction.Rejected, actorId, at);
        return Result.Ok();
    }

    /// <summary>Records the delivery of the access export of a verified access case; a repeated delivery is audited again.</summary>
    /// <param name="actorId">The authenticated actor.</param>
    /// <param name="at">The UTC instant of the delivery.</param>
    /// <returns>Success, or a conflict when the case is not a verified or completed access case.</returns>
    public Result RecordAccessExport(string actorId, DateTimeOffset at)
    {
        var invalidActor = ValidateActor(actorId, at);
        if (invalidActor.IsFailure)
        {
            return invalidActor;
        }

        var allowed = EnsureCanExport();
        if (allowed.IsFailure)
        {
            return allowed;
        }

        ExportDeliveryCount++;
        LastExportedAt = at;
        if (Status == SubjectRequestStatus.Verified)
        {
            Close(SubjectRequestStatus.Completed, actorId, at);
        }

        Raise(SubjectRequestAction.ExportDelivered, actorId, at);
        return Result.Ok();
    }

    /// <summary>Checks, without changing the case, that its access export may be delivered.</summary>
    /// <returns>Success, or a conflict when the case is not a verified or completed access case.</returns>
    public Result EnsureCanExport()
    {
        if (Kind != SubjectRequestKind.Access)
        {
            return SubjectRequestErrors.WrongKind();
        }

        return Status is SubjectRequestStatus.Verified or SubjectRequestStatus.Completed ? Result.Ok() : SubjectRequestErrors.StateConflict();
    }

    /// <summary>Requests the erasure of a verified erasure case; the case then waits for an approval under the staffing rule.</summary>
    /// <param name="actorId">The authenticated requester.</param>
    /// <param name="at">The UTC instant of the request.</param>
    /// <param name="staffing">The active staff at request time.</param>
    /// <returns>Success, or a conflict when the case is not a verified erasure case.</returns>
    public Result RequestErasure(string actorId, DateTimeOffset at, ActiveStaff staffing)
    {
        ArgumentNullException.ThrowIfNull(staffing);
        var invalidActor = ValidateActor(actorId, at);
        if (invalidActor.IsFailure)
        {
            return invalidActor;
        }

        if (Kind != SubjectRequestKind.Erasure)
        {
            return SubjectRequestErrors.WrongKind();
        }

        if (Status != SubjectRequestStatus.Verified)
        {
            return SubjectRequestErrors.StateConflict();
        }

        ErasureRequestedBy = actorId;
        ErasureRequestedAt = at;
        ErasureRequestActiveStaffCount = staffing.Count;
        Status = SubjectRequestStatus.AwaitingErasureApproval;
        Raise(SubjectRequestAction.ErasureRequested, actorId, at, activeStaffCount: staffing.Count);
        return Result.Ok();
    }

    /// <summary>
    /// Checks, without changing the case, that the approver may approve the pending erasure: with one active member the
    /// sole member may; with two or more, now or when the erasure was requested, the approver must be a different, active member.
    /// </summary>
    /// <param name="approverId">The authenticated approver.</param>
    /// <param name="staffing">The active staff at decision time.</param>
    /// <returns>Success, or a conflict.</returns>
    public Result EnsureCanApproveErasure(string approverId, ActiveStaff staffing)
    {
        ArgumentNullException.ThrowIfNull(staffing);
        if (Status != SubjectRequestStatus.AwaitingErasureApproval || ErasureRequestedBy is null || ErasureRequestedAt is not { } requestedAt)
        {
            return SubjectRequestErrors.StateConflict();
        }

        return staffing.SatisfiesSecondPersonRule(ErasureRequestedBy, approverId, requestedAt)
            ? Result.Ok()
            : SubjectRequestErrors.IndependentApproverRequired();
    }

    /// <summary>Approves the pending erasure and records the outcome of carrying it out, or its refusal under a retention exception.</summary>
    /// <param name="approverId">The authenticated approver.</param>
    /// <param name="at">The UTC instant of the approval.</param>
    /// <param name="staffing">The active staff at decision time.</param>
    /// <param name="outcome">The outcome of carrying out the erasure.</param>
    /// <returns>Success, or a failure that leaves the case unchanged.</returns>
    public Result ApproveErasure(string approverId, DateTimeOffset at, ActiveStaff staffing, SubjectErasureOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        var invalidActor = ValidateActor(approverId, at);
        if (invalidActor.IsFailure)
        {
            return invalidActor;
        }

        var allowed = EnsureCanApproveErasure(approverId, staffing);
        if (allowed.IsFailure)
        {
            return allowed;
        }

        if (at < ErasureRequestedAt)
        {
            return SubjectRequestErrors.Invalid("actor");
        }

        ErasureApprovedBy = approverId;
        ErasureApprovedAt = at;
        ErasureApprovalActiveStaffCount = staffing.Count;
        if (outcome.Refusal is { } refusal)
        {
            RefusalReason = refusal;
            Close(SubjectRequestStatus.Refused, approverId, at);
            Raise(SubjectRequestAction.ErasureRefused, approverId, at, activeStaffCount: staffing.Count, refusalReason: refusal);
            return Result.Ok();
        }

        ErasedDraftRevisionCount = outcome.ErasedDraftRevisions;
        RetainedFinalizedRevisionCount = outcome.RetainedFinalizedRevisions;
        CustomerAnonymized = outcome.CustomerAnonymized;
        ErasedBookingNoteCount = outcome.ErasedBookingNotes;
        RestrictedFinancialRecordCount = outcome.RestrictedFinancialRecords;
        Close(SubjectRequestStatus.Completed, approverId, at);
        Raise(
            SubjectRequestAction.ErasureCompleted,
            approverId,
            at,
            activeStaffCount: staffing.Count,
            erasedRecordCount: outcome.ErasedRecords,
            retainedRecordCount: outcome.RetainedRecords);
        return Result.Ok();
    }

    /// <summary>
    /// Returns the changes made since the last call, in order, for the disposition history, and forgets them. A command
    /// records them in the transaction that saves the case.
    /// </summary>
    /// <returns>The changes not yet handed out.</returns>
    public IReadOnlyList<SubjectRequestRecordedChange> TakeUnrecordedChanges()
    {
        SubjectRequestRecordedChange[] changes = [.. _unrecordedChanges];
        _unrecordedChanges.Clear();
        return changes;
    }

    /// <summary>Returns whether the case already shows a change the disposition history records, or a later one.</summary>
    /// <param name="change">The recorded change.</param>
    /// <returns><see langword="true" /> when a restore replay has nothing to apply.</returns>
    public bool Reflects(SubjectRequestRecordedChange change)
    {
        ArgumentNullException.ThrowIfNull(change);

        return change.Action switch
        {
            SubjectRequestAction.Opened => true,
            SubjectRequestAction.IdentityVerified => VerifiedAt is not null,
            SubjectRequestAction.ExportDelivered => LastExportedAt >= change.OccurredAt,
            SubjectRequestAction.ErasureRequested => ErasureRequestedAt is not null,
            SubjectRequestAction.ErasureCompleted or SubjectRequestAction.ErasureRefused => ErasureApprovedAt is not null,
            SubjectRequestAction.Rejected => Status == SubjectRequestStatus.Rejected,
            _ => false,
        };
    }

    /// <summary>
    /// Applies a change the disposition history records to this restored case, with the recorded actor, time and staff count.
    /// The staffing rule and the retention exceptions were decided at the source of record, so they are not evaluated again,
    /// and nothing is audited. The outcome counts of an erasure and the evidence reference of a verification stay empty,
    /// because the history does not hold them.
    /// </summary>
    /// <param name="change">The recorded change.</param>
    /// <returns>Success, or a conflict when the case is not in the state the change starts from.</returns>
    public Result Restore(SubjectRequestRecordedChange change)
    {
        ArgumentNullException.ThrowIfNull(change);

        if (change.CaseId != Id || change.SubjectCustomerId != SubjectCustomerId || change.Kind != Kind
            || !ValidActor(change.ActorId) || !Utc(change.OccurredAt))
        {
            return SubjectRequestErrors.StateConflict();
        }

        return change.Action switch
        {
            SubjectRequestAction.IdentityVerified => RestoreVerification(change),
            SubjectRequestAction.ExportDelivered => RestoreExport(change),
            SubjectRequestAction.ErasureRequested => RestoreErasureRequest(change),
            SubjectRequestAction.ErasureCompleted or SubjectRequestAction.ErasureRefused => RestoreErasureDecision(change),
            SubjectRequestAction.Rejected => RestoreRejection(change),
            _ => SubjectRequestErrors.StateConflict(),
        };
    }

    /// <inheritdoc />
    public IReadOnlyCollection<IDomainEvent> GetDomainEvents() => _events.AsReadOnly();

    /// <inheritdoc />
    public void ClearDomainEvents() => _events.Clear();

    /// <inheritdoc />
    public override string ToString() => $"SubjectRequestCase {Id:N} [redacted]";

    private Result RestoreVerification(SubjectRequestRecordedChange change)
    {
        if (Status != SubjectRequestStatus.AwaitingVerification || change.VerificationMethod is not { } method || !Enum.IsDefined(method))
        {
            return SubjectRequestErrors.StateConflict();
        }

        VerificationMethod = method;
        VerifiedBy = change.ActorId;
        VerifiedAt = change.OccurredAt;
        Status = SubjectRequestStatus.Verified;
        return Result.Ok();
    }

    private Result RestoreExport(SubjectRequestRecordedChange change)
    {
        if (EnsureCanExport().IsFailure)
        {
            return SubjectRequestErrors.StateConflict();
        }

        ExportDeliveryCount++;
        LastExportedAt = change.OccurredAt;
        if (Status == SubjectRequestStatus.Verified)
        {
            Close(SubjectRequestStatus.Completed, change.ActorId, change.OccurredAt);
        }

        return Result.Ok();
    }

    private Result RestoreErasureRequest(SubjectRequestRecordedChange change)
    {
        if (Kind != SubjectRequestKind.Erasure || Status != SubjectRequestStatus.Verified || change.ActiveStaffCount is not { } staffCount || staffCount < 1)
        {
            return SubjectRequestErrors.StateConflict();
        }

        ErasureRequestedBy = change.ActorId;
        ErasureRequestedAt = change.OccurredAt;
        ErasureRequestActiveStaffCount = staffCount;
        Status = SubjectRequestStatus.AwaitingErasureApproval;
        return Result.Ok();
    }

    private Result RestoreErasureDecision(SubjectRequestRecordedChange change)
    {
        var refused = change.Action == SubjectRequestAction.ErasureRefused;
        if (Status != SubjectRequestStatus.AwaitingErasureApproval || change.ActiveStaffCount is not { } staffCount || staffCount < 1
            || change.OccurredAt < ErasureRequestedAt || refused != (change.RefusalReason is not null)
            || (change.RefusalReason is { } reason && !Enum.IsDefined(reason)))
        {
            return SubjectRequestErrors.StateConflict();
        }

        ErasureApprovedBy = change.ActorId;
        ErasureApprovedAt = change.OccurredAt;
        ErasureApprovalActiveStaffCount = staffCount;
        RefusalReason = change.RefusalReason;
        Close(refused ? SubjectRequestStatus.Refused : SubjectRequestStatus.Completed, change.ActorId, change.OccurredAt);
        return Result.Ok();
    }

    private Result RestoreRejection(SubjectRequestRecordedChange change)
    {
        if (IsClosed || !IsOpaqueCode(change.RejectionReasonCode))
        {
            return SubjectRequestErrors.StateConflict();
        }

        RejectionReasonCode = change.RejectionReasonCode;
        Close(SubjectRequestStatus.Rejected, change.ActorId, change.OccurredAt);
        return Result.Ok();
    }

    private void Close(SubjectRequestStatus status, string actorId, DateTimeOffset at)
    {
        Status = status;
        ClosedBy = actorId;
        ClosedAt = at;
    }

    private void Raise(
        SubjectRequestAction action,
        string actorId,
        DateTimeOffset at,
        int? activeStaffCount = null,
        IdentityVerificationMethod? verificationMethod = null,
        SubjectRequestRefusalReason? refusalReason = null,
        int? erasedRecordCount = null,
        int? retainedRecordCount = null)
    {
        _unrecordedChanges.Add(new SubjectRequestRecordedChange(Id, SubjectCustomerId, Kind, action, actorId, at)
        {
            ActiveStaffCount = activeStaffCount,
            VerificationMethod = verificationMethod,
            RefusalReason = refusalReason,
            RejectionReasonCode = action == SubjectRequestAction.Rejected ? RejectionReasonCode : null,
        });
        _events.Add(new SubjectRequestChangedDomainEvent(
            Guid.CreateVersion7(),
            Id,
            action,
            Status,
            actorId,
            activeStaffCount,
            verificationMethod,
            refusalReason,
            erasedRecordCount,
            retainedRecordCount,
            at));
    }

    private static Result ValidateActor(string actorId, DateTimeOffset at) =>
        ValidActor(actorId) && Utc(at) ? Result.Ok() : SubjectRequestErrors.Invalid("actor");

    private static bool ValidActor(string? actorId) =>
        !string.IsNullOrWhiteSpace(actorId) && actorId.Length <= SubjectRequestLimits.MaxActorIdLength
        && string.Equals(actorId, actorId.Trim(), StringComparison.Ordinal) && !actorId.Any(char.IsControl);

    private static bool Utc(DateTimeOffset value) => value != default && value.Offset == TimeSpan.Zero;
}
