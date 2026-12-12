using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class ManagementWebServiceSchemeTests
{
    [Fact]
    public async Task Production_host_resolves_service_names_to_https_only_by_default()
    {
        // Arrange
        await using var host = new ProductionManagementWebTestHost("management.example.test");

        // Act
        var (allowAllSchemes, allowedSchemes) = host.ReadServiceSchemes();

        // Assert
        allowAllSchemes.ShouldBeFalse();
        allowedSchemes.ShouldBe(["https"]);
    }

    [Fact]
    public async Task Production_host_resolves_service_names_to_the_schemes_the_deployment_lists()
    {
        // Arrange
        var settings = new Dictionary<string, string?>
        {
            ["ServiceDefaults:AllowedServiceSchemes:0"] = "https",
            ["ServiceDefaults:AllowedServiceSchemes:1"] = "http"
        };
        await using var host = new ProductionManagementWebTestHost("management.example.test", settings);

        // Act
        var (allowAllSchemes, allowedSchemes) = host.ReadServiceSchemes();

        // Assert
        allowAllSchemes.ShouldBeFalse();
        allowedSchemes.ShouldBe(["https", "http"]);
    }
}
