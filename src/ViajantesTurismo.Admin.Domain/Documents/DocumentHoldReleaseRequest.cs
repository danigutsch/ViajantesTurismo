using SharedKernel.Domain;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>
/// A request to release a disposition hold on a document lineage. With one active staff member the sole Admin's request is
/// approved at once. With two or more, the hold stays in effect until a different active member approves the request.
/// Both decisions record the active staff count they used. A pending request can be withdrawn, which keeps the hold.
/// </summary>
public sealed class DocumentHoldReleaseRequest : IAggregateRoot<Guid>
{
    /// <summary>The maximum length of an opaque release reason code.</summary>
    public const int MaxReasonCodeLength = 128;

    /// <summary>The maximum length of an authenticated opaque actor identifier.</summary>
    public const int MaxActorIdLength = DocumentAuditLimits.MaxActorIdLength;

    private DocumentHoldReleaseRequest(
        Guid id,
        Guid holdId,
        Guid documentLineageId,
        string proposedBy,
        string reasonCode,
        DateTimeOffset proposedAt,
        int requestActiveStaffCount)
    {
        Id = id;
        HoldId = holdId;
        DocumentLineageId = documentLineageId;
        ProposedBy = proposedBy;
        ReasonCode = reasonCode;
        ProposedAt = proposedAt;
        RequestActiveStaffCount = requestActiveStaffCount;
    }

    /// <summary>Gets the request identifier.</summary>
    public Guid Id
    {
        get; private init;
    }

    /// <summary>Version of the request, which every stored change raises.</summary>
    /// <remarks>The save raises it, so a method of the request never does.</remarks>
    public long Version { get; private set; } = 1;

    /// <summary>Gets the hold the request would release.</summary>
    public Guid HoldId
    {
        get; private init;
    }

    /// <summary>Gets the lineage the hold restrains.</summary>
    public Guid DocumentLineageId
    {
        get; private init;
    }

    /// <summary>Gets the authenticated actor who requested the release.</summary>
    public string ProposedBy
    {
        get; private init;
    }

    /// <summary>Gets the opaque reason code recorded with the release.</summary>
    public string ReasonCode
    {
        get; private init;
    }

    /// <summary>Gets the UTC request instant.</summary>
    public DateTimeOffset ProposedAt
    {
        get; private init;
    }

    /// <summary>Gets the active staff count read when the release was requested.</summary>
    public int RequestActiveStaffCount
    {
        get; private init;
    }

    /// <summary>Gets the actor who approved the release, when decided.</summary>
    public string? ApprovedBy
    {
        get; private set;
    }

    /// <summary>Gets the UTC approval instant, when decided.</summary>
    public DateTimeOffset? ApprovedAt
    {
        get; private set;
    }

    /// <summary>Gets the active staff count read when the release was approved, when decided.</summary>
    public int? ApprovalActiveStaffCount
    {
        get; private set;
    }

    /// <summary>Gets whether the release still awaits approval, so the hold stays in effect.</summary>
    public bool IsPending => ApprovedAt is null;

    /// <summary>Requests a release and approves it at once when the requester may release alone.</summary>
    /// <param name="id">The client-generated request identifier.</param>
    /// <param name="holdId">The hold to release.</param>
    /// <param name="documentLineageId">The lineage the hold restrains.</param>
    /// <param name="proposedBy">The authenticated requester.</param>
    /// <param name="reasonCode">The opaque reason code.</param>
    /// <param name="at">The UTC request instant.</param>
    /// <param name="staffing">The active staff at request time.</param>
    /// <returns>The request, pending or approved, or a validation failure.</returns>
    public static Result<DocumentHoldReleaseRequest> Request(
        Guid id,
        Guid holdId,
        Guid documentLineageId,
        string proposedBy,
        string reasonCode,
        DateTimeOffset at,
        ActiveStaff staffing)
    {
        ArgumentNullException.ThrowIfNull(staffing);
        if (id == Guid.Empty || holdId == Guid.Empty || documentLineageId == Guid.Empty)
        {
            return DocumentHoldReleaseErrors.Invalid("hold").ConvertError<DocumentHoldReleaseRequest>();
        }

        if (!ValidActor(proposedBy) || !Utc(at))
        {
            return DocumentHoldReleaseErrors.Invalid("actor").ConvertError<DocumentHoldReleaseRequest>();
        }

        if (!IsValidReasonCode(reasonCode))
        {
            return DocumentHoldReleaseErrors.Invalid("reasonCode").ConvertError<DocumentHoldReleaseRequest>();
        }

        var request = new DocumentHoldReleaseRequest(id, holdId, documentLineageId, proposedBy, reasonCode, at, staffing.Count);
        if (staffing.SatisfiesSecondPersonRule(proposedBy, proposedBy))
        {
            request.Decide(proposedBy, at, staffing);
        }

        return Result.Ok(request);
    }

    /// <summary>
    /// Makes a recorded request pending again in a restored database. The staffing rule was decided at the source, so the
    /// request keeps its recorded staff count and is not approved here, whatever the staffing is now.
    /// </summary>
    /// <param name="proposal">The recorded request.</param>
    /// <returns>The pending request, or a validation failure.</returns>
    public static Result<DocumentHoldReleaseRequest> RestorePending(DocumentHoldReleaseProposal proposal)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        if (proposal.RequestId == Guid.Empty || proposal.HoldId == Guid.Empty || proposal.DocumentLineageId == Guid.Empty)
        {
            return DocumentHoldReleaseErrors.Invalid("hold").ConvertError<DocumentHoldReleaseRequest>();
        }

        if (!ValidActor(proposal.ProposedBy) || !Utc(proposal.ProposedAt) || proposal.ActiveStaffCount < 0)
        {
            return DocumentHoldReleaseErrors.Invalid("actor").ConvertError<DocumentHoldReleaseRequest>();
        }

        if (!IsValidReasonCode(proposal.ReasonCode))
        {
            return DocumentHoldReleaseErrors.Invalid("reasonCode").ConvertError<DocumentHoldReleaseRequest>();
        }

        return Result.Ok(new DocumentHoldReleaseRequest(
            proposal.RequestId,
            proposal.HoldId,
            proposal.DocumentLineageId,
            proposal.ProposedBy,
            proposal.ReasonCode,
            proposal.ProposedAt,
            proposal.ActiveStaffCount));
    }

    /// <summary>Returns the recorded fields of the request for the disposition history.</summary>
    /// <returns>The proposal.</returns>
    public DocumentHoldReleaseProposal ToProposal() =>
        new(Id, HoldId, DocumentLineageId, ProposedBy, ReasonCode, ProposedAt, RequestActiveStaffCount);

    /// <summary>Returns whether a release reason is an opaque code: ASCII letters, digits and <c>. _ : -</c>, at most <see cref="MaxReasonCodeLength" /> long.</summary>
    /// <param name="reasonCode">The submitted reason code.</param>
    /// <returns><see langword="true" /> when the code is valid.</returns>
    public static bool IsValidReasonCode(string? reasonCode) =>
        !string.IsNullOrEmpty(reasonCode) && reasonCode.Length <= MaxReasonCodeLength
        && reasonCode.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or ':' or '-');

    /// <summary>Approves a pending release; with two or more active members the approver must be a different active member.</summary>
    /// <param name="approverId">The authenticated approver.</param>
    /// <param name="at">The UTC approval instant.</param>
    /// <param name="staffing">The active staff at decision time.</param>
    /// <returns>Success, or a conflict when the request is decided or the approver cannot satisfy the control.</returns>
    public Result Approve(string approverId, DateTimeOffset at, ActiveStaff staffing)
    {
        ArgumentNullException.ThrowIfNull(staffing);
        if (!IsPending)
        {
            return DocumentHoldReleaseErrors.AlreadyDecided();
        }

        if (!ValidActor(approverId) || !Utc(at) || at < ProposedAt)
        {
            return DocumentHoldReleaseErrors.Invalid("actor");
        }

        if (!staffing.SatisfiesSecondPersonRule(ProposedBy, approverId, ProposedAt))
        {
            return DocumentHoldReleaseErrors.IndependentApproverRequired();
        }

        Decide(approverId, at, staffing);
        return Result.Ok();
    }

    /// <summary>
    /// Decides a pending request in a restored database as the source recorded its approval. The second-person rule was
    /// decided at the source, so it is not evaluated again.
    /// </summary>
    /// <param name="approvedBy">The recorded approver.</param>
    /// <param name="approvedAt">The recorded UTC approval instant.</param>
    /// <param name="activeStaffCount">The active staff count the approval read.</param>
    /// <returns>Success, a conflict when the request is decided, or a validation failure.</returns>
    public Result RestoreApproval(string approvedBy, DateTimeOffset approvedAt, int activeStaffCount)
    {
        if (!IsPending)
        {
            return DocumentHoldReleaseErrors.AlreadyDecided();
        }

        if (!ValidActor(approvedBy) || !Utc(approvedAt) || approvedAt < ProposedAt || activeStaffCount < 0)
        {
            return DocumentHoldReleaseErrors.Invalid("actor");
        }

        ApprovedBy = approvedBy;
        ApprovedAt = approvedAt;
        ApprovalActiveStaffCount = activeStaffCount;
        return Result.Ok();
    }

    /// <summary>
    /// Withdraws a pending release so the hold stays in effect and a new release can be requested. The store removes a
    /// withdrawn request; the audit trail keeps the request and its withdrawal.
    /// </summary>
    /// <param name="actorId">The authenticated actor who withdraws the request.</param>
    /// <param name="at">The UTC withdrawal instant.</param>
    /// <returns>Success, a conflict when the request is decided, or a validation failure.</returns>
    public Result Withdraw(string actorId, DateTimeOffset at)
    {
        if (!IsPending)
        {
            return DocumentHoldReleaseErrors.AlreadyDecided();
        }

        return ValidActor(actorId) && Utc(at) && at >= ProposedAt ? Result.Ok() : DocumentHoldReleaseErrors.Invalid("actor");
    }

    /// <inheritdoc />
    public IReadOnlyCollection<IDomainEvent> GetDomainEvents() => [];

    /// <inheritdoc />
    public void ClearDomainEvents()
    {
    }

    private void Decide(string approverId, DateTimeOffset at, ActiveStaff staffing)
    {
        ApprovedBy = approverId;
        ApprovedAt = at;
        ApprovalActiveStaffCount = staffing.Count;
    }

    private static bool ValidActor(string? actorId) =>
        !string.IsNullOrWhiteSpace(actorId) && actorId.Length <= MaxActorIdLength && !actorId.Any(char.IsControl);

    private static bool Utc(DateTimeOffset value) => value != default && value.Offset == TimeSpan.Zero;
}
