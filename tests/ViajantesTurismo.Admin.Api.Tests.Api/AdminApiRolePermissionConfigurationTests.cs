using SharedKernel.Testing.AspNetCore;
using ViajantesTurismo.Testing;

namespace ViajantesTurismo.Admin.Api.Tests.Api;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
[Trait(SharedKernel.Testing.TestTraitNames.HostName, SharedKernel.Testing.TestTraitValues.TestServerHost)]
public sealed class AdminApiRolePermissionConfigurationTests
{
    private const string RolePermissionsSection = "Admin:Authorization:RolePermissions";

    private static readonly Uri ErrorDocumentation = new("/api/v1/docs/errors", UriKind.Relative);

    // WHY: an unknown sort answers 400 after authorization and before any database access.
    private static readonly Uri CustomerPageWithUnknownSort = new("/api/v1/customers/page?sort=unknown", UriKind.Relative);

    [Fact]
    public async Task A_configured_map_gives_a_role_one_permission_and_takes_another_away()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var map = new RolePermissionMap(AdminAuthorization.PermissionsByRole)
            .Grant("Reader", AdminAuthorization.DocumentationRead)
            .Revoke("Reader", AdminAuthorization.CustomerRead);
        await using var defaultFactory = AdminApiTestHost.Create();
        await using var configuredFactory = AdminApiTestHost.Create(
            configureConfiguration: configuration => map.WriteTo(configuration, RolePermissionsSection));
        using var defaultReader = defaultFactory.CreateClientAs("Reader");
        using var configuredReader = configuredFactory.CreateClientAs("Reader");

        // Act
        using var documentationByDefault = await defaultReader.GetAsync(ErrorDocumentation, ct);
        using var customersByDefault = await defaultReader.GetAsync(CustomerPageWithUnknownSort, ct);
        using var documentationWhenConfigured = await configuredReader.GetAsync(ErrorDocumentation, ct);
        using var customersWhenConfigured = await configuredReader.GetAsync(CustomerPageWithUnknownSort, ct);

        // Assert
        documentationByDefault.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        customersByDefault.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        documentationWhenConfigured.StatusCode.ShouldBe(HttpStatusCode.OK);
        customersWhenConfigured.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_configured_map_with_a_new_role_admits_that_role_and_no_longer_a_role_it_leaves_out()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var factory = AdminApiTestHost.Create(configureConfiguration: configuration =>
        {
            foreach (var (index, permission) in AdminAuthorization.AllPermissions.Index())
            {
                configuration[$"{RolePermissionsSection}:Owner:{index}"] = permission;
            }
        });
        using var owner = factory.CreateClientAs("Owner");
        using var admin = factory.CreateClientAs("Admin");

        // Act
        using var ownerResponse = await owner.GetAsync(ErrorDocumentation, ct);
        using var adminResponse = await admin.GetAsync(ErrorDocumentation, ct);

        // Assert
        ownerResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        adminResponse.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Startup_fails_and_names_the_role_when_the_map_grants_an_unknown_permission()
    {
        // Arrange
        var map = new RolePermissionMap(AdminAuthorization.PermissionsByRole).Grant("Reader", "customer.raed");
        await using var factory = AdminApiTestHost.Create(
            configureConfiguration: configuration => map.WriteTo(configuration, RolePermissionsSection));

        // Act
        var failure = factory.StartupFailure();

        // Assert
        var report = failure.ToString();
        report.ShouldContain($"{RolePermissionsSection}:Reader grants the unknown permission 'customer.raed'", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Startup_fails_and_names_the_permission_when_no_role_holds_it()
    {
        // Arrange
        var map = new RolePermissionMap(AdminAuthorization.PermissionsByRole).Revoke("Admin", AdminAuthorization.StaffManage);
        await using var factory = AdminApiTestHost.Create(
            configureConfiguration: configuration => map.WriteTo(configuration, RolePermissionsSection));

        // Act
        var failure = factory.StartupFailure();

        // Assert
        var report = failure.ToString();
        report.ShouldContain($"{RolePermissionsSection} grants 'staff.manage' to no role", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Startup_fails_when_a_role_has_one_text_instead_of_a_list()
    {
        // Arrange
        var map = new RolePermissionMap(AdminAuthorization.PermissionsByRole);
        await using var factory = AdminApiTestHost.Create(configureConfiguration: configuration =>
        {
            map.WriteTo(configuration, RolePermissionsSection);
            configuration[$"{RolePermissionsSection}:Auditor"] = "booking.read,tour.read";
        });

        // Act
        var failure = factory.StartupFailure();

        // Assert
        var report = failure.ToString();
        report.ShouldContain($"{RolePermissionsSection}:Auditor grants the unknown permission 'booking.read,tour.read'", StringComparison.Ordinal);
    }
}
