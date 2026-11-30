using Microsoft.Extensions.Options;

namespace ViajantesTurismo.Catalog.ApiServiceTests;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
[SharedKernel.Testing.TestHost(SharedKernel.Testing.TestHost.TestServer)]
[Collection(CatalogTelemetryGroup.Name)]
public sealed class CatalogApiClientAddressTrustTests
{
    [Fact]
    public async Task Production_host_fails_startup_when_nothing_says_where_the_client_address_comes_from()
    {
        // Arrange
        await using var factory = CatalogApiTestHost.Create(
            "Production",
            configuration => configuration.Remove("Security:ForwardedHeaders:DirectClientConnections"));
        Action start = () => factory.CreateClient().Dispose();

        // Act
        var failure = start.ShouldThrow<OptionsValidationException>();

        // Assert
        failure.Message.ShouldContain("catalog-public-read", StringComparison.Ordinal);
        failure.Message.ShouldContain("DirectClientConnections", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Production_host_starts_when_a_trusted_network_is_configured()
    {
        // Arrange
        await using var factory = CatalogApiTestHost.Create(
            "Production",
            configuration =>
            {
                configuration.Remove("Security:ForwardedHeaders:DirectClientConnections");
                configuration["Security:ForwardedHeaders:KnownNetworks:0"] = "192.0.2.0/24";
                configuration["Security:ForwardedHeaders:ForwardLimit"] = "1";
            });
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri("/alive", UriKind.Relative), TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
