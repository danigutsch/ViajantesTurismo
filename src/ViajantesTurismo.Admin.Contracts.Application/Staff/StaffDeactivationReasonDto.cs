using System.Text.Json.Serialization;

namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Why a staff member is deactivated. The audit keeps the code and never a free-text explanation.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<StaffDeactivationReasonDto>))]
public enum StaffDeactivationReasonDto
{
    /// <summary>No reason chosen; deactivation rejects it.</summary>
    None = 0,

    /// <summary>The person left the company.</summary>
    LeftTheCompany = 1,

    /// <summary>The person stays but no longer needs access, for example after a change of responsibilities.</summary>
    ChangedResponsibilities = 2,

    /// <summary>The access is withdrawn because of a security concern.</summary>
    SecurityConcern = 3,

    /// <summary>Another reason that the codes do not name.</summary>
    Other = 4,
}
