using ViajantesTurismo.Admin.Api;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Api;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
public sealed class AdminAuthorizationTests
{
    [Fact]
    public void Role_mapping_is_allowlisted_and_case_sensitive()
    {
        // Arrange
        string[] expectedRoles = ["Admin", "Operator", "Reader", "OperationsScheduleController"];

        // Act
        var permissionsByRole = AdminAuthorization.PermissionsByRole;

        // Assert
        permissionsByRole.Keys.Except(expectedRoles, StringComparer.Ordinal).ShouldBeEmpty();
        expectedRoles.Except(permissionsByRole.Keys, StringComparer.Ordinal).ShouldBeEmpty();
        permissionsByRole.ContainsKey("admin").ShouldBeFalse();
        permissionsByRole.ContainsKey("Auditor").ShouldBeFalse();
    }

    [Fact]
    public void Admin_role_can_read_and_control_the_schedule_and_run_branding_recovery()
    {
        // Arrange
        string[] expectedPermissions =
        [
            AdminAuthorization.BookingRead,
            AdminAuthorization.BookingWrite,
            AdminAuthorization.BookingDelete,
            AdminAuthorization.BrandingRecovery,
            AdminAuthorization.CustomerImport,
            AdminAuthorization.CustomerRead,
            AdminAuthorization.CustomerSensitiveRead,
            AdminAuthorization.CustomerWrite,
            AdminAuthorization.DocumentManage,
            AdminAuthorization.DocumentHold,
            AdminAuthorization.DispositionHistory,
            AdminAuthorization.DocumentationRead,
            AdminAuthorization.OperationsRead,
            AdminAuthorization.OperationsMessagingControl,
            AdminAuthorization.OperationsScheduleRead,
            AdminAuthorization.OperationsScheduleControl,
            AdminAuthorization.PaymentManage,
            AdminAuthorization.PaymentRead,
            AdminAuthorization.PaymentWrite,
            AdminAuthorization.PrivacySubjectRequest,
            AdminAuthorization.StaffManage,
            AdminAuthorization.TourRead,
            AdminAuthorization.TourDelete,
            AdminAuthorization.TourSettingsWrite,
            AdminAuthorization.TourWrite
        ];

        // Act
        var actualPermissions = AdminAuthorization.PermissionsByRole["Admin"];

        // Assert
        actualPermissions.Except(expectedPermissions, StringComparer.Ordinal).ShouldBeEmpty();
        expectedPermissions.Except(actualPermissions, StringComparer.Ordinal).ShouldBeEmpty();
    }

    [Fact]
    public void Only_the_admin_role_can_record_export_and_replay_the_disposition_history()
    {
        // Arrange
        var permissionsByRole = AdminAuthorization.PermissionsByRole;

        // Act
        var granted = permissionsByRole
            .Where(role => role.Value.Contains(AdminAuthorization.DispositionHistory, StringComparer.Ordinal))
            .Select(role => role.Key)
            .ToArray();

        // Assert
        granted.ShouldBe(["Admin"]);
    }

    [Fact]
    public void Only_the_admin_role_can_load_bodies_and_control_messaging()
    {
        // Arrange
        var permissionsByRole = AdminAuthorization.PermissionsByRole;

        // Act
        var granted = permissionsByRole
            .Where(role => role.Value.Contains(AdminAuthorization.OperationsMessagingControl, StringComparer.Ordinal))
            .Select(role => role.Key)
            .ToArray();

        // Assert
        granted.ShouldBe(["Admin"]);
    }

    [Fact]
    public void Schedule_controller_role_receives_only_schedule_read_and_control()
    {
        // Arrange
        string[] expectedPermissions = [AdminAuthorization.OperationsScheduleRead, AdminAuthorization.OperationsScheduleControl];

        // Act
        var actualPermissions = AdminAuthorization.PermissionsByRole["OperationsScheduleController"];

        // Assert
        actualPermissions.Except(expectedPermissions, StringComparer.Ordinal).ShouldBeEmpty();
        expectedPermissions.Except(actualPermissions, StringComparer.Ordinal).ShouldBeEmpty();
        actualPermissions.ShouldNotContain(AdminAuthorization.BrandingRecovery);
    }

    [Fact]
    public void Operator_role_reads_customer_names_but_excludes_destructive_and_sensitive_customer_permissions()
    {
        // Arrange
        string[] expectedPermissions =
        [
            AdminAuthorization.BookingRead,
            AdminAuthorization.BookingWrite,
            AdminAuthorization.CustomerRead,
            AdminAuthorization.DocumentationRead,
            AdminAuthorization.PaymentRead,
            AdminAuthorization.PaymentWrite,
            AdminAuthorization.TourRead,
            AdminAuthorization.TourWrite
        ];

        // Act
        var actualPermissions = AdminAuthorization.PermissionsByRole["Operator"];

        // Assert
        actualPermissions.Except(expectedPermissions, StringComparer.Ordinal).ShouldBeEmpty();
        expectedPermissions.Except(actualPermissions, StringComparer.Ordinal).ShouldBeEmpty();
        actualPermissions.ShouldNotContain(AdminAuthorization.BookingDelete);
        actualPermissions.ShouldNotContain(AdminAuthorization.CustomerImport);
        actualPermissions.ShouldNotContain(AdminAuthorization.CustomerSensitiveRead);
        actualPermissions.ShouldNotContain(AdminAuthorization.CustomerWrite);
        actualPermissions.ShouldNotContain(AdminAuthorization.DocumentManage);
        actualPermissions.ShouldNotContain(AdminAuthorization.DocumentHold);
        actualPermissions.ShouldNotContain(AdminAuthorization.PaymentManage);
        actualPermissions.ShouldNotContain(AdminAuthorization.BrandingRecovery);
    }

    [Fact]
    public void Reader_role_receives_only_the_read_permissions_of_the_collection_endpoints()
    {
        // Arrange
        string[] expectedPermissions =
        [
            AdminAuthorization.BookingRead,
            AdminAuthorization.CustomerRead,
            AdminAuthorization.CustomerSensitiveRead,
            AdminAuthorization.PaymentRead,
            AdminAuthorization.TourRead
        ];

        // Act
        var actualPermissions = AdminAuthorization.PermissionsByRole["Reader"];

        // Assert
        actualPermissions.Except(expectedPermissions, StringComparer.Ordinal).ShouldBeEmpty();
        expectedPermissions.Except(actualPermissions, StringComparer.Ordinal).ShouldBeEmpty();
        actualPermissions.ShouldNotContain(AdminAuthorization.BookingWrite);
        actualPermissions.ShouldNotContain(AdminAuthorization.BookingDelete);
        actualPermissions.ShouldNotContain(AdminAuthorization.CustomerWrite);
        actualPermissions.ShouldNotContain(AdminAuthorization.CustomerImport);
        actualPermissions.ShouldNotContain(AdminAuthorization.DocumentManage);
        actualPermissions.ShouldNotContain(AdminAuthorization.DocumentHold);
        actualPermissions.ShouldNotContain(AdminAuthorization.PaymentManage);
        actualPermissions.ShouldNotContain(AdminAuthorization.PaymentWrite);
        actualPermissions.ShouldNotContain(AdminAuthorization.TourWrite);
        actualPermissions.ShouldNotContain(AdminAuthorization.BrandingRecovery);
    }

    [Fact]
    public void Only_the_admin_role_holds_the_data_subject_request_permission()
    {
        // Act
        var holders = AdminAuthorization.PermissionsByRole
            .Where(role => role.Value.Contains(AdminAuthorization.PrivacySubjectRequest, StringComparer.Ordinal))
            .Select(role => role.Key);

        // Assert
        holders.ShouldBe(["Admin"]);
    }

    [Fact]
    public void Every_permission_of_every_role_is_registered_once_as_a_policy_and_the_admin_role_holds_all_of_them()
    {
        // Arrange
        var granted = AdminAuthorization.PermissionsByRole.Values.SelectMany(static permissions => permissions).ToHashSet(StringComparer.Ordinal);

        // Act
        var all = AdminAuthorization.AllPermissions;

        // Assert
        all.Count.ShouldBe(all.Distinct(StringComparer.Ordinal).Count());
        all.ToHashSet(StringComparer.Ordinal).SetEquals(granted).ShouldBeTrue();
        AdminAuthorization.PermissionsByRole["Admin"].ToHashSet(StringComparer.Ordinal).IsSupersetOf(all).ShouldBeTrue();
    }
}
