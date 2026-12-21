using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Staff;

/// <summary>Assertions on the active staff counted at decision time.</summary>
internal static class StaffingAssertions
{
    /// <summary>Asserts that only the deciding Admin is active, so no second person is required.</summary>
    public static void ShouldCountOnlyTheSoleAdmin(this ActiveStaff staff)
    {
        staff.Count.ShouldBe(1);
        staff.RequiresSecondPerson.ShouldBeFalse();
    }
}
