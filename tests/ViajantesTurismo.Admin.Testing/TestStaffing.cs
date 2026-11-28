using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Testing;

/// <summary>Provides active staff snapshots for tests of staffing-aware controls.</summary>
public static class TestStaffing
{
    /// <summary>Gets a company of one active member, where the sole Admin completes two-person controls alone.</summary>
    public static ActiveStaff SoleAdmin { get; } = ActiveStaff.Of(["owner"]);
}
