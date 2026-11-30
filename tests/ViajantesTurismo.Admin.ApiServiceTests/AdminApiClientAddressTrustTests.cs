using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace ViajantesTurismo.Admin.ApiServiceTests;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
[Trait(SharedKernel.Testing.TestTraitNames.HostName, SharedKernel.Testing.TestTraitValues.TestServerHost)]
public sealed class AdminApiClientAddressTrustTests
{
    [Fact]
    public async Task Production_host_fails_startup_when_nothing_says_where_the_client_address_comes_from()
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create(
            environment: Environments.Production,
            configureConfiguration: configuration => configuration.Remove("Security:ForwardedHeaders:DirectClientConnections"));
        Action start = () => factory.CreateClient().Dispose();

        // Act
        var failure = start.ShouldThrow<OptionsValidationException>();

        // Assert
        failure.Message.ShouldContain("admin-mutation", StringComparison.Ordinal);
        failure.Message.ShouldContain("DirectClientConnections", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Production_host_starts_when_a_trusted_proxy_is_configured()
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create(
            environment: Environments.Production,
            configureConfiguration: configuration =>
            {
                configuration.Remove("Security:ForwardedHeaders:DirectClientConnections");
                configuration["Security:ForwardedHeaders:KnownProxies:0"] = "192.0.2.10";
            });
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri("/alive", UriKind.Relative), TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
