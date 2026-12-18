namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>One staff directory entry.</summary>
public sealed record GetStaffMemberDto
{
    /// <summary>Gets the member identifier.</summary>
    public required Guid Id
    {
        get; init;
    }

    /// <summary>Gets the authenticated opaque subject identifier.</summary>
    public required string SubjectId
    {
        get; init;
    }

    /// <summary>Gets the display name.</summary>
    public required string DisplayName
    {
        get; init;
    }

    /// <summary>Gets the member's role.</summary>
    public required StaffRoleDto Role
    {
        get; init;
    }

    /// <summary>Gets whether the member counts as active staff.</summary>
    public required bool IsActive
    {
        get; init;
    }

    /// <summary>Gets the UTC registration instant.</summary>
    public required DateTimeOffset RegisteredAt
    {
        get; init;
    }

    /// <summary>Gets the UTC deactivation instant, when inactive.</summary>
    public DateTimeOffset? DeactivatedAt
    {
        get; init;
    }

    /// <inheritdoc />
    public override string ToString() => "GetStaffMemberDto [redacted]";
}
