using Microsoft.Extensions.Hosting;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class ManagementWebEndpointPermissionTests
{
    private static readonly Dictionary<string, string> Exclusions = new()
    {
        ["GET,HEAD /{**path:file}"] = "The framework adds it to an unpublished build and offers no builder for it; the fallback policy admits staff only."
    };

    [Fact]
    public async Task Every_route_in_production_names_a_policy_or_is_anonymous()
    {
        // Arrange
        await using var host = new ProductionManagementWebTestHost("management.example.test");

        // Act
        var services = host.Services;

        // Assert
        services.ShouldNamePermissionOnEveryEndpoint(Exclusions);
    }

    [Fact]
    public async Task Every_route_in_development_names_a_policy_or_is_anonymous()
    {
        // Arrange
        await using var factory = WebApplicationTestHost.Create<App>(
            environment: Environments.Development,
            configuration: ManagementAuthenticationTestConfiguration.CreateSettings());

        // Act
        var services = factory.Services;

        // Assert
        services.ShouldNamePermissionOnEveryEndpoint(Exclusions);
    }
}
