using System.ComponentModel.DataAnnotations;

namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Registers a new active staff member. The registering Admin comes from the authenticated principal.</summary>
public sealed record CreateStaffMemberDto
{
    /// <summary>Gets the identifier the caller chose for the new staff member. Sending it again is a conflict, never a second staff member.</summary>
    [Required]
    public required Guid Id
    {
        get; init;
    }

    /// <summary>Gets the member's authenticated opaque subject identifier at the identity provider.</summary>
    [Required]
    [StringLength(ContractConstants.MaxStaffSubjectIdLength, MinimumLength = 1)]
    public required string SubjectId
    {
        get; init;
    }

    /// <summary>Gets the display name shown to Admins.</summary>
    [Required]
    [StringLength(ContractConstants.MaxStaffDisplayNameLength, MinimumLength = 1)]
    public required string DisplayName
    {
        get; init;
    }

    /// <summary>Gets the member's role. Only an Admin counts toward two-person controls; an Operator or Reader is listed only.</summary>
    [Required]
    public required StaffRoleDto Role
    {
        get; init;
    }

    /// <summary>
    /// Gets whether the registering Admin confirms that the person holds the role at the identity provider. Required for the Admin role,
    /// because the directory counts an Admin as an approver but only the provider grants the permissions to approve.
    /// </summary>
    public bool RoleConfirmed
    {
        get; init;
    }

    /// <inheritdoc />
    public override string ToString() => "CreateStaffMemberDto [redacted]";
}
