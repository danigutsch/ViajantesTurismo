using System.Text.Json.Serialization;

namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>The role of a staff member. Only an Admin can approve, so only Admins count toward two-person controls.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<StaffRoleDto>))]
public enum StaffRoleDto
{
    /// <summary>No role chosen; registration rejects it.</summary>
    None = 0,

    /// <summary>Manages the company and approves two-person controls; every company has at least one active Admin.</summary>
    Admin = 1,

    /// <summary>Works on bookings and tours; listed in the directory but never counts toward two-person controls.</summary>
    Operator = 2,

    /// <summary>Reads data; listed in the directory but never counts toward two-person controls.</summary>
    Reader = 3,
}
