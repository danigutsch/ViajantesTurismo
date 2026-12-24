using Microsoft.Extensions.Hosting;
using SharedKernel.Testing.AspNetCore;

namespace ViajantesTurismo.Admin.Api.Tests.Api;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
[Trait(SharedKernel.Testing.TestTraitNames.HostName, SharedKernel.Testing.TestTraitValues.TestServerHost)]
public sealed class AdminApiEndpointPermissionTests
{
    [Fact]
    public async Task Every_route_in_production_names_a_permission_or_is_anonymous()
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create(environment: Environments.Production);

        // Act
        var services = factory.Services;

        // Assert
        services.ShouldNamePermissionOnEveryEndpoint();
    }

    [Fact]
    public async Task Every_route_in_development_names_a_permission_or_is_anonymous()
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create(environment: Environments.Development);

        // Act
        var services = factory.Services;

        // Assert
        services.ShouldNamePermissionOnEveryEndpoint(new Dictionary<string, string>
        {
            ["GET /openapi/{documentName}.json"] = "Mapped in Development only, for every signed-in caller; it describes the contract that the repository publishes."
        });
    }
}
