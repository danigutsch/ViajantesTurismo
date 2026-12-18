using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Management.Web.Components.Pages.Staff;

/// <summary>Holds the values typed into the add-staff-member form.</summary>
internal sealed class StaffMemberFormModel
{
    /// <summary>Gets the identifier of the member being added. Every submit of the same form sends it.</summary>
    public Guid MemberId { get; } = Guid.CreateVersion7();

    /// <summary>Gets or sets the member's subject identifier at the identity provider.</summary>
    public string SubjectId { get; set; } = string.Empty;

    /// <summary>Gets or sets the display name.</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Gets or sets the role; it defaults to the one that grants the least, so a new Admin is a deliberate choice.</summary>
    public StaffRoleDto Role { get; set; } = StaffRoleDto.Operator;

    /// <summary>Gets or sets whether the Admin confirms that the person holds the role at the identity provider; an Admin needs it.</summary>
    public bool RoleConfirmed
    {
        get; set;
    }
}
