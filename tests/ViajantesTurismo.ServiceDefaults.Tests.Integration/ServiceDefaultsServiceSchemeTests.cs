using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace ViajantesTurismo.ServiceDefaults.Tests.Integration;

[Trait(SharedKernel.Testing.TestTraitNames.AreaName, TestTraits.ServiceDefaultsArea)]
public static class ServiceDefaultsServiceSchemeTests
{
    [Fact]
    public static void Development_host_resolves_service_names_to_every_scheme()
    {
        // Arrange
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Development });

        // Act
        HostDefaults.Add(builder);
        using var host = HostDefaults.Build(builder);
        var (allowAllSchemes, _) = host.ServiceSchemes;

        // Assert
        allowAllSchemes.ShouldBeTrue();
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public static void Non_development_host_resolves_service_names_to_https_only_by_default(string environment)
    {
        // Arrange
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = environment });

        // Act
        HostDefaults.Add(builder);
        using var host = HostDefaults.Build(builder);
        var (allowAllSchemes, allowedSchemes) = host.ServiceSchemes;

        // Assert
        allowAllSchemes.ShouldBeFalse();
        allowedSchemes.ShouldBe(["https"]);
    }

    [Fact]
    public static void Non_development_host_resolves_service_names_to_the_schemes_the_deployment_lists()
    {
        // Arrange
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Production });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ServiceDefaults:AllowedServiceSchemes:0"] = "https",
            ["ServiceDefaults:AllowedServiceSchemes:1"] = "http"
        });

        // Act
        HostDefaults.Add(builder);
        using var host = HostDefaults.Build(builder);
        var (allowAllSchemes, allowedSchemes) = host.ServiceSchemes;

        // Assert
        allowAllSchemes.ShouldBeFalse();
        allowedSchemes.ShouldBe(["https", "http"]);
    }
}
