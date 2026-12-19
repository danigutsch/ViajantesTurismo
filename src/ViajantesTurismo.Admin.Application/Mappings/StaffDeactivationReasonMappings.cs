using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Mappings;

/// <summary>Maps staff deactivation reasons from the contract to the domain without accepting undefined values.</summary>
public static class StaffDeactivationReasonMappings
{
    /// <summary>Maps a contract reason to its domain reason.</summary>
    /// <param name="value">The contract reason.</param>
    /// <returns>The domain reason.</returns>
    public static StaffDeactivationReason Map(StaffDeactivationReasonDto value) => value switch
    {
        StaffDeactivationReasonDto.None => StaffDeactivationReason.None,
        StaffDeactivationReasonDto.LeftTheCompany => StaffDeactivationReason.LeftTheCompany,
        StaffDeactivationReasonDto.ChangedResponsibilities => StaffDeactivationReason.ChangedResponsibilities,
        StaffDeactivationReasonDto.SecurityConcern => StaffDeactivationReason.SecurityConcern,
        StaffDeactivationReasonDto.Other => StaffDeactivationReason.Other,
        _ => throw new ArgumentOutOfRangeException(nameof(value), "Unknown staff deactivation reason."),
    };
}
