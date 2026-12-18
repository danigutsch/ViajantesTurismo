using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Mappings;

/// <summary>Maps staff roles between the domain and the contract without accepting undefined values.</summary>
public static class StaffRoleMappings
{
    /// <summary>Maps a domain role to its contract label.</summary>
    /// <param name="value">The domain role.</param>
    /// <returns>The contract role.</returns>
    public static StaffRoleDto Map(StaffRole value) => value switch
    {
        StaffRole.None => StaffRoleDto.None,
        StaffRole.Admin => StaffRoleDto.Admin,
        StaffRole.Operator => StaffRoleDto.Operator,
        StaffRole.Reader => StaffRoleDto.Reader,
        _ => throw new ArgumentOutOfRangeException(nameof(value), "Unknown staff role."),
    };

    /// <summary>Maps a contract role to its domain role.</summary>
    /// <param name="value">The contract role.</param>
    /// <returns>The domain role.</returns>
    public static StaffRole Map(StaffRoleDto value) => value switch
    {
        StaffRoleDto.None => StaffRole.None,
        StaffRoleDto.Admin => StaffRole.Admin,
        StaffRoleDto.Operator => StaffRole.Operator,
        StaffRoleDto.Reader => StaffRole.Reader,
        _ => throw new ArgumentOutOfRangeException(nameof(value), "Unknown staff role."),
    };
}
