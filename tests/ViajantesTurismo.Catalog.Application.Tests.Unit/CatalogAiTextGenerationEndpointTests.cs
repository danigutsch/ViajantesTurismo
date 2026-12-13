using Microsoft.Extensions.Hosting;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
public sealed class CatalogAiTextGenerationEndpointTests
{
    [Theory]
    [InlineData("Production", "http://provider.example:4000")]
    [InlineData("Staging", "http://provider.example:4000")]
    [InlineData("Production", "ftp://provider.example")]
    [InlineData("Production", "provider.example/v1")]
    [InlineData("Development", "provider.example/v1")]
    [InlineData("Development", "ftp://provider.example")]
    public void Registration_rejects_an_invalid_or_insecure_provider_endpoint(string environmentName, string endpoint)
    {
        // Act
        var registration = () => CatalogAiTextGenerationTestServices.Register(environmentName, endpoint);

        // Assert
        var exception = registration.ShouldThrow<InvalidOperationException>();
        exception.Message.ShouldContain("AI:ImageText:LiteLlm:Endpoint", StringComparison.Ordinal);
        exception.Message.ShouldNotContain("provider.example", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Production", "https://provider.example/")]
    [InlineData("Development", "https://provider.example/")]
    [InlineData("Development", "http://localhost:4000/")]
    public void Registration_accepts_a_secure_provider_endpoint_and_a_plain_one_only_in_development(string environmentName, string endpoint)
    {
        // Act
        var options = CatalogAiTextGenerationTestServices.Register(environmentName, endpoint);

        // Assert
        options.Endpoint.ShouldBe(new Uri(endpoint));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void Registration_leaves_the_provider_unconfigured_without_an_endpoint(string? endpoint)
    {
        // Act
        var options = CatalogAiTextGenerationTestServices.Register(Environments.Production, endpoint);

        // Assert
        options.Endpoint.ShouldBeNull();
    }
}
