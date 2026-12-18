namespace ViajantesTurismo.Admin.Domain.Staff;

/// <summary>Decides what each <see cref="StaffRole" /> may do in two-person controls.</summary>
public static class StaffRoles
{
    /// <summary>Returns whether a value is a role that a member can hold: defined and not <see cref="StaffRole.None" />.</summary>
    /// <param name="role">The value to check.</param>
    /// <returns><see langword="true" /> when a member can hold the role.</returns>
    public static bool IsAssignable(StaffRole role) => role != StaffRole.None && Enum.IsDefined(role);

    /// <summary>Returns whether members of a role can approve a two-person control, so they count toward the second-person rule.</summary>
    /// <param name="role">The role.</param>
    /// <returns><see langword="true" /> when the role is <see cref="StaffRole.Admin" />.</returns>
    public static bool CanApprove(this StaffRole role) => role == StaffRole.Admin;
}
