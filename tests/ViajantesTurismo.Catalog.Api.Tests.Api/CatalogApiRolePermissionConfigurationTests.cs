using ViajantesTurismo.Branding.AspNetCore;

namespace ViajantesTurismo.Catalog.Api.Tests.Api;

/// <summary>Verifies that a deployment can change the Catalog role to permission map through configuration.</summary>
[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
[SharedKernel.Testing.TestHost(SharedKernel.Testing.TestHost.TestServer)]
public sealed class CatalogApiRolePermissionConfigurationTests
{
    private const string RolePermissionsSection = "Catalog:Authorization:RolePermissions";
    private const string BrandingRolePermissionsSection = "Branding:Authorization:RolePermissions";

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

    [Fact]
    public async Task A_configured_branding_map_takes_a_permission_away_without_changing_the_catalog_map()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tour = Guid.CreateVersion7();
        var settings = new Uri("/api/v1/branding/settings", UriKind.Relative);
        var map = new RolePermissionMap(BrandingModule.PermissionsByRole).Revoke("Operator", "branding.read");
        await using var defaultHost = CatalogApiTestHost.CreateAnonymous();
        await using var configuredHost = CatalogApiTestHost.CreateAnonymous(configuration => map.WriteTo(configuration, BrandingRolePermissionsSection));
        await using var defaultFactory = BrandingApiTestHost.WithBranding(defaultHost, TestBrandingSettingsStore.Seeded());
        await using var configuredFactory = BrandingApiTestHost.WithBranding(configuredHost, TestBrandingSettingsStore.Seeded());
        using var defaultOperator = defaultFactory.CreateClient();
        using var configuredOperator = configuredFactory.CreateClient();
        using var catalogOperator = configuredFactory.CreateClientAs("Operator");
        CatalogApiTestHost.ConfigureBrandingClient(defaultOperator, "Operator");
        CatalogApiTestHost.ConfigureBrandingClient(configuredOperator, "Operator");

        // Act
        using var settingsByDefault = await defaultOperator.GetAsync(settings, ct);
        using var settingsWhenConfigured = await configuredOperator.GetAsync(settings, ct);
        using var tourWhenConfigured = await catalogOperator.GetAsync(CatalogTourRoutes.Tour(tour), ct);

        // Assert
        settingsByDefault.StatusCode.ShouldBe(HttpStatusCode.OK);
        settingsWhenConfigured.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        tourWhenConfigured.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Startup_fails_when_the_branding_map_leaves_a_permission_to_no_role()
    {
        // Arrange
        await using var factory = CatalogApiTestHost.CreateAnonymous(
            static configuration => configuration[$"{BrandingRolePermissionsSection}:Admin:0"] = "branding.read");

        // Act
        var failure = factory.StartupFailure();

        // Assert
        var report = failure.ToString();
        report.ShouldContain($"{BrandingRolePermissionsSection} grants 'branding.write' to no role", StringComparison.Ordinal);
    }
}
