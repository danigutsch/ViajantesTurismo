using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Staff;

public sealed class StaffRolesTests
{
    [Theory]
    [InlineData(StaffRole.Admin, true)]
    [InlineData(StaffRole.Operator, false)]
    [InlineData(StaffRole.Reader, false)]
    [InlineData(StaffRole.None, false)]
    public void Only_an_admin_can_approve(StaffRole role, bool expected)
    {
        // Arrange and Act
        var canApprove = role.CanApprove();

        // Assert
        canApprove.ShouldBe(expected);
    }

    [Theory]
    [InlineData(StaffRole.Admin, true)]
    [InlineData(StaffRole.Operator, true)]
    [InlineData(StaffRole.Reader, true)]
    [InlineData(StaffRole.None, false)]
    [InlineData((StaffRole)42, false)]
    public void Only_a_defined_role_other_than_none_is_assignable(StaffRole role, bool expected)
    {
        // Arrange and Act
        var assignable = StaffRoles.IsAssignable(role);

        // Assert
        assignable.ShouldBe(expected);
    }
}
