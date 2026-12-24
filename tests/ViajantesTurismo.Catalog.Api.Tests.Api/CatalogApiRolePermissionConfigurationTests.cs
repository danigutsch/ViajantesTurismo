namespace ViajantesTurismo.Catalog.Api.Tests.Api;

/// <summary>Verifies that a deployment can change the Catalog role to permission map through configuration.</summary>
[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
[SharedKernel.Testing.TestHost(SharedKernel.Testing.TestHost.TestServer)]
public sealed class CatalogApiRolePermissionConfigurationTests
{
    private const string RolePermissionsSection = "Catalog:Authorization:RolePermissions";

    [Fact]
    public async Task A_configured_map_gives_a_role_one_permission_and_takes_another_away()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tour = Guid.CreateVersion7();
        var map = new RolePermissionMap(CatalogAuthorization.PermissionsByRole)
            .Grant("Operator", CatalogAuthorization.PhotoRights)
            .Revoke("Operator", CatalogAuthorization.CatalogRead);
        var photoCredit = new Uri($"/api/v1/catalog/media/images/{Guid.CreateVersion7()}/credit", UriKind.Relative);
        await using var defaultFactory = CatalogApiTestHost.CreateAnonymous();
        await using var configuredFactory = CatalogApiTestHost.CreateAnonymous(configuration => map.WriteTo(configuration, RolePermissionsSection));
        using var defaultOperator = defaultFactory.CreateClientAs("Operator");
        using var configuredOperator = configuredFactory.CreateClientAs("Operator");

        // Act
        using var creditByDefault = await defaultOperator.GetAsync(photoCredit, ct);
        using var tourByDefault = await defaultOperator.GetAsync(CatalogTourRoutes.Tour(tour), ct);
        using var creditWhenConfigured = await configuredOperator.GetAsync(photoCredit, ct);
        using var tourWhenConfigured = await configuredOperator.GetAsync(CatalogTourRoutes.Tour(tour), ct);

        // Assert
        creditByDefault.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        tourByDefault.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        creditWhenConfigured.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        tourWhenConfigured.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Startup_fails_and_names_every_unknown_and_every_unheld_permission_at_once()
    {
        // Arrange
        var map = new RolePermissionMap(CatalogAuthorization.PermissionsByRole)
            .Grant("Operator", "staff.manage")
            .Revoke("Admin", CatalogAuthorization.PhotoRights);
        await using var factory = CatalogApiTestHost.CreateAnonymous(configuration => map.WriteTo(configuration, RolePermissionsSection));

        // Act
        var failure = factory.StartupFailure();

        // Assert
        var report = failure.ToString();
        report.ShouldContain($"{RolePermissionsSection}:Operator grants the unknown permission 'staff.manage'", StringComparison.Ordinal);
        report.ShouldContain($"{RolePermissionsSection} grants 'catalog.photo-rights' to no role", StringComparison.Ordinal);
    }
}
