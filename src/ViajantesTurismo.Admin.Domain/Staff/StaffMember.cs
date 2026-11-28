using SharedKernel.Domain;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Staff;

/// <summary>An entry of the Admin-managed staff directory that binds an authenticated subject to a display name.</summary>
/// <remarks>
/// Active members define the company's staff count, which decides whether two-person controls need a second, distinct
/// person. Members are deactivated, never deleted, so earlier decisions keep their context. Every change raises a
/// metadata-only audit event that names neither the display name nor the subject of the member.
/// </remarks>
public sealed class StaffMember : IAggregateRoot<Guid>
{
    /// <summary>The fixed identifier of the initial member, so concurrent first uses cannot both create one.</summary>
    public static readonly Guid InitialMemberId = Guid.Parse("01938a6e-0000-7000-8000-000000000001");

    private readonly List<IDomainEvent> _events = [];

    private StaffMember(Guid id, string subjectId, string displayName, DateTimeOffset registeredAt)
    {
        Id = id;
        SubjectId = subjectId;
        DisplayName = displayName;
        RegisteredAt = registeredAt;
        IsActive = true;
    }

    /// <summary>Gets the stable member identifier.</summary>
    public Guid Id
    {
        get; private init;
    }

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

        var member = new StaffMember(InitialMemberId, subjectId, displayName, at);
        member.Raise(StaffDirectoryChange.Initialized, subjectId, 1, at);
        return Result.Ok(member);
    }

    /// <summary>Registers a new active member.</summary>
    /// <param name="id">The client-generated member identifier, reused across transaction attempts.</param>
    /// <param name="subjectId">The authenticated subject of the new member.</param>
    /// <param name="displayName">The display name.</param>
    /// <param name="actorId">The Admin who registers the member.</param>
    /// <param name="at">The UTC registration instant.</param>
    /// <param name="current">The active staff before the registration.</param>
    /// <returns>The new member, a validation failure, or a conflict when the subject is already active.</returns>
    public static Result<StaffMember> Register(Guid id, string subjectId, string displayName, string actorId, DateTimeOffset at, ActiveStaff current)
    {
        ArgumentNullException.ThrowIfNull(current);
        if (id == Guid.Empty || id == InitialMemberId)
        {
            return StaffErrors.Invalid("id").ConvertError<StaffMember>();
        }

        var invalid = Validate(subjectId, displayName, actorId, at);
        if (invalid.IsFailure)
        {
            return invalid.ConvertError<StaffMember>();
        }

        if (current.Includes(subjectId))
        {
            return StaffErrors.AlreadyRegistered().ConvertError<StaffMember>();
        }

        var member = new StaffMember(id, subjectId, displayName, at);
        member.Raise(StaffDirectoryChange.Added, actorId, current.Count + 1, at);
        return Result.Ok(member);
    }

    /// <summary>Deactivates the member so it no longer counts as active staff or satisfies a second-person control.</summary>
    /// <param name="actorId">The Admin who deactivates the member.</param>
    /// <param name="at">The UTC deactivation instant.</param>
    /// <param name="current">The active staff before the change.</param>
    /// <returns>Success, or a conflict when the member is inactive or the last active member.</returns>
    public Result Deactivate(string actorId, DateTimeOffset at, ActiveStaff current)
    {
        ArgumentNullException.ThrowIfNull(current);
        if (!ValidSubject(actorId) || !Utc(at))
        {
            return StaffErrors.Invalid("actor");
        }

        if (!IsActive)
        {
            return StaffErrors.AlreadyInactive();
        }

        if (current.Count <= 1)
        {
            return StaffErrors.LastActiveMember();
        }

        IsActive = false;
        DeactivatedAt = at;
        Raise(StaffDirectoryChange.Deactivated, actorId, current.Includes(SubjectId) ? current.Count - 1 : current.Count, at);
        return Result.Ok();
    }

    /// <inheritdoc />
    public IReadOnlyCollection<IDomainEvent> GetDomainEvents() => _events.AsReadOnly();

    /// <inheritdoc />
    public void ClearDomainEvents() => _events.Clear();

    private void Raise(StaffDirectoryChange change, string actorId, int activeStaffCount, DateTimeOffset at) =>
        _events.Add(new StaffDirectoryChangedDomainEvent(Guid.CreateVersion7(), Id, change, actorId, activeStaffCount, at));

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
