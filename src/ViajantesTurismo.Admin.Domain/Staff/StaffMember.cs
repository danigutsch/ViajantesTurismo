using SharedKernel.Domain;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Staff;

/// <summary>An entry of the Admin-managed staff directory that binds an authenticated subject to a display name.</summary>
/// <remarks>
/// Active members whose role can approve (Admin) define the company's approver count, which decides whether two-person controls
/// need a second, distinct person; an Operator or a Reader is listed but never counts. A company with one Admin and any number of
/// Operators or Readers therefore completes every control with that Admin alone. Members are deactivated, never deleted, so earlier
/// decisions keep their context. Every change raises a metadata-only audit event that names neither the display name nor the subject
/// of the member.
/// </remarks>
public sealed class StaffMember : IAggregateRoot<Guid>
{
    private readonly List<IDomainEvent> _events = [];

    private StaffMember(Guid id, string subjectId, string displayName, StaffRole role, DateTimeOffset registeredAt)
    {
        Id = id;
        SubjectId = subjectId;
        DisplayName = displayName;
        Role = role;
        RegisteredAt = registeredAt;
        IsActive = true;
    }

    /// <summary>Gets the stable member identifier.</summary>
    public Guid Id
    {
        get; private init;
    }

    /// <summary>Gets the directory that the member belongs to.</summary>
    public Guid DirectoryId { get; private init; } = StaffDirectory.DirectoryId;

    /// <summary>Gets the authenticated opaque subject identifier.</summary>
    public string SubjectId
    {
        get; private init;
    }

    /// <summary>Gets the staff display name shown to Admins.</summary>
    public string DisplayName
    {
        get; private init;
    }

    /// <summary>Gets the member's role, which decides whether the member counts toward two-person controls.</summary>
    public StaffRole Role
    {
        get; private set;
    }

    /// <summary>Gets whether the member counts as active staff.</summary>
    public bool IsActive
    {
        get; private set;
    }

    /// <summary>Gets the UTC registration instant.</summary>
    public DateTimeOffset RegisteredAt
    {
        get; private init;
    }

    /// <summary>Gets the UTC deactivation instant, when inactive.</summary>
    public DateTimeOffset? DeactivatedAt
    {
        get; private set;
    }

    /// <summary>Creates the first member of an empty directory, so a fresh installation counts one active member.</summary>
    /// <param name="subjectId">The authenticated subject of the first Admin.</param>
    /// <param name="displayName">The display name.</param>
    /// <param name="at">The UTC registration instant.</param>
    /// <returns>The initial member, or a validation failure.</returns>
    public static Result<StaffMember> RegisterInitial(string subjectId, string displayName, DateTimeOffset at)
    {
        var invalid = Validate(subjectId, displayName, subjectId, at);
        if (invalid.IsFailure)
        {
            return invalid.ConvertError<StaffMember>();
        }

        var member = new StaffMember(Guid.CreateVersion7(), subjectId, displayName, StaffRole.Admin, at);
        member.Raise(StaffDirectoryChange.Initialized, subjectId, 1, at);
        return Result.Ok(member);
    }

    /// <summary>Registers a new active member.</summary>
    /// <param name="id">The identifier that the caller chose for the member.</param>
    /// <param name="subjectId">The authenticated subject of the new member.</param>
    /// <param name="displayName">The display name.</param>
    /// <param name="role">The member's role.</param>
    /// <param name="actorId">The Admin who registers the member.</param>
    /// <param name="at">The UTC registration instant.</param>
    /// <param name="current">The active approvers before the registration.</param>
    /// <returns>The new member, a validation failure, or a conflict when the subject is already active.</returns>
    public static Result<StaffMember> Register(Guid id, string subjectId, string displayName, StaffRole role, string actorId, DateTimeOffset at, ActiveStaff current)
    {
        ArgumentNullException.ThrowIfNull(current);
        if (id == Guid.Empty)
        {
            return StaffErrors.Invalid("id").ConvertError<StaffMember>();
        }

        var invalid = Validate(subjectId, displayName, actorId, at);
        if (invalid.IsFailure)
        {
            return invalid.ConvertError<StaffMember>();
        }

        if (!StaffRoles.IsAssignable(role))
        {
            return StaffErrors.Invalid("role").ConvertError<StaffMember>();
        }

        if (current.Includes(subjectId))
        {
            return StaffErrors.AlreadyRegistered().ConvertError<StaffMember>();
        }

        var member = new StaffMember(id, subjectId, displayName, role, at);
        member.Raise(StaffDirectoryChange.Added, actorId, role.CanApprove() ? current.Count + 1 : current.Count, at);
        return Result.Ok(member);
    }

    /// <summary>Deactivates the member so it no longer counts as an active approver or satisfies a second-person control.</summary>
    /// <param name="reason">Why the member is deactivated; it is audited as a code.</param>
    /// <param name="actorId">The Admin who deactivates the member.</param>
    /// <param name="at">The UTC deactivation instant.</param>
    /// <param name="current">The active approvers before the change.</param>
    /// <returns>Success, a validation failure for an unnamed reason, or a conflict when the member is inactive or the last active Admin. An Operator or Reader can always be deactivated.</returns>
    public Result Deactivate(StaffDeactivationReason reason, string actorId, DateTimeOffset at, ActiveStaff current)
    {
        ArgumentNullException.ThrowIfNull(current);
        if (!ValidSubject(actorId) || !Utc(at))
        {
            return StaffErrors.Invalid("actor");
        }

        if (reason == StaffDeactivationReason.None || !Enum.IsDefined(reason))
        {
            return StaffErrors.Invalid("reason");
        }

        if (!IsActive)
        {
            return StaffErrors.AlreadyInactive();
        }

        if (Role.CanApprove() && current.Count <= 1)
        {
            return StaffErrors.LastActiveAdmin();
        }

        IsActive = false;
        DeactivatedAt = at;
        Raise(StaffDirectoryChange.Deactivated, actorId, Role.CanApprove() && current.Includes(SubjectId) ? current.Count - 1 : current.Count, at, reason);
        return Result.Ok();
    }

    /// <summary>Changes the role of an active member, which adds or removes an approver when the Admin role is gained or lost.</summary>
    /// <param name="role">The new role.</param>
    /// <param name="actorId">The Admin who changes the role.</param>
    /// <param name="at">The UTC instant of the change.</param>
    /// <param name="current">The active approvers before the change.</param>
    /// <returns>Success, a validation failure, or a conflict when the member is inactive, already holds the role, or is the last active Admin and would lose it.</returns>
    public Result ChangeRole(StaffRole role, string actorId, DateTimeOffset at, ActiveStaff current)
    {
        ArgumentNullException.ThrowIfNull(current);
        if (!ValidSubject(actorId) || !Utc(at))
        {
            return StaffErrors.Invalid("actor");
        }

        if (!StaffRoles.IsAssignable(role))
        {
            return StaffErrors.Invalid("role");
        }

        if (!IsActive)
        {
            return StaffErrors.MemberInactive();
        }

        if (role == Role)
        {
            return StaffErrors.RoleUnchanged();
        }

        var losesApproval = Role.CanApprove() && !role.CanApprove();
        if (losesApproval && current.Count <= 1)
        {
            return StaffErrors.LastActiveAdmin();
        }

        var gainsApproval = !Role.CanApprove() && role.CanApprove();
        Role = role;
        Raise(StaffDirectoryChange.RoleChanged, actorId, gainsApproval ? current.Count + 1 : losesApproval ? current.Count - 1 : current.Count, at);
        return Result.Ok();
    }

    /// <inheritdoc />
    public IReadOnlyCollection<IDomainEvent> GetDomainEvents() => _events.AsReadOnly();

    /// <inheritdoc />
    public void ClearDomainEvents() => _events.Clear();

    private void Raise(StaffDirectoryChange change, string actorId, int activeStaffCount, DateTimeOffset at, StaffDeactivationReason? reason = null) =>
        _events.Add(new StaffDirectoryChangedDomainEvent(Guid.CreateVersion7(), Id, change, actorId, activeStaffCount, at, reason));

    private static Result Validate(string subjectId, string displayName, string actorId, DateTimeOffset at)
    {
        if (!ValidSubject(subjectId))
        {
            return StaffErrors.Invalid("subjectId");
        }

        if (string.IsNullOrWhiteSpace(displayName) || displayName.Length > StaffDirectoryLimits.MaxDisplayNameLength
            || !string.Equals(displayName, displayName.Trim(), StringComparison.Ordinal) || displayName.Any(char.IsControl))
        {
            return StaffErrors.Invalid("displayName");
        }

        return ValidSubject(actorId) && Utc(at) ? Result.Ok() : StaffErrors.Invalid("actor");
    }

    private static bool ValidSubject(string? subjectId) =>
        !string.IsNullOrWhiteSpace(subjectId) && subjectId.Length <= StaffDirectoryLimits.MaxSubjectIdLength
        && string.Equals(subjectId, subjectId.Trim(), StringComparison.Ordinal) && !subjectId.Any(char.IsControl);

    private static bool Utc(DateTimeOffset value) => value != default && value.Offset == TimeSpan.Zero;
}
