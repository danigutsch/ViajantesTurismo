using System.ComponentModel.DataAnnotations;

namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Deactivates a staff member. The Admin who deactivates comes from the authenticated principal.</summary>
public sealed record DeactivateStaffMemberDto
{
    /// <summary>Gets why the member is deactivated. It is audited as a code.</summary>
    [Required]
    public required StaffDeactivationReasonDto Reason
    {
        get; init;
    }

    /// <inheritdoc />
    public override string ToString() => "DeactivateStaffMemberDto [redacted]";
}
