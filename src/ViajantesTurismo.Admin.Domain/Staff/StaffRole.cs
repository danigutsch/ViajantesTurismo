namespace ViajantesTurismo.Admin.Domain.Staff;

/// <summary>
/// The role of a staff member. The names are the identity provider's role names that the Admin API maps to permissions, so the
/// directory and the authorization policies share one list.
/// </summary>
public enum StaffRole
{
    /// <summary>No role chosen; never valid for a member.</summary>
    None = 0,

    /// <summary>Manages the company and decides every two-person control. Every company has at least one active Admin.</summary>
    Admin = 1,

    /// <summary>Works on bookings and tours but cannot approve; listed in the directory only.</summary>
    Operator = 2,

    /// <summary>Reads data but cannot approve; listed in the directory only.</summary>
    Reader = 3,
}
