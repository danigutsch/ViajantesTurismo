using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Staff;

public sealed class StaffRoleAuthorizationTests
{
    [Fact]
    public void Every_staff_role_has_a_permission_mapping()
    {
        // Arrange
        var roles = Enum.GetValues<StaffRole>().Where(StaffRoles.IsAssignable).Select(role => role.ToString());

        // Act
        var unmapped = roles.Where(role => !AdminAuthorization.PermissionsByRole.ContainsKey(role)).ToArray();

        // Assert
        unmapped.ShouldBeEmpty();
    }

    [Fact]
    public void Only_roles_that_can_approve_hold_the_staff_management_permission()
    {
        // Arrange
        var roles = Enum.GetValues<StaffRole>().Where(StaffRoles.IsAssignable).ToArray();

        // Act
        var approvers = roles.Where(role => role.CanApprove()).ToArray();
        var managers = roles.Where(role => AdminAuthorization.PermissionsByRole[role.ToString()].Contains(AdminAuthorization.StaffManage)).ToArray();

        // Assert
        approvers.ShouldBe(managers);
    }
}
