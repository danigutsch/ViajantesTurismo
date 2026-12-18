using System.ComponentModel.DataAnnotations;

namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Changes the role of an active staff member. The Admin who changes it comes from the authenticated principal.</summary>
public sealed record ChangeStaffMemberRoleDto
{
    /// <summary>Gets the new role. Only an Admin counts toward two-person controls.</summary>
    [Required]
    public required StaffRoleDto Role
    {
        get; init;
    }

    /// <summary>
    /// Gets whether the Admin confirms that the person holds the new role at the identity provider. Required for the Admin role, because
    /// the directory counts an Admin as an approver but only the provider grants the permissions to approve.
    /// </summary>
    public bool RoleConfirmed
    {
        get; init;
    }

    /// <inheritdoc />
    public override string ToString() => "ChangeStaffMemberRoleDto [redacted]";
}
