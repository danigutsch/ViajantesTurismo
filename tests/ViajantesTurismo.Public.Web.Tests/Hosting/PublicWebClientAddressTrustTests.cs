using Microsoft.Extensions.Options;

namespace ViajantesTurismo.Public.Web.Tests.Hosting;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class PublicWebClientAddressTrustTests
{
    [Fact]
    public async Task Production_host_fails_startup_when_nothing_says_where_the_client_address_comes_from()
    {
        // Arrange
        var configuration = new Dictionary<string, string?> { ["Security:ForwardedHeaders:DirectClientConnections"] = bool.FalseString };
        await using var factory = PublicWebTestHost.CreateFactory(
            environment: "Production",
            canonicalOrigin: "https://public.example.test",
            configuration: configuration);
        Action start = () => factory.CreateClient().Dispose();

        // Act
        var failure = start.ShouldThrow<OptionsValidationException>();

        // Assert
        failure.Message.ShouldContain("public-web-read", StringComparison.Ordinal);
        failure.Message.ShouldContain("DirectClientConnections", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Production_host_starts_when_a_trusted_proxy_is_configured()
    {
        // Arrange
        var configuration = new Dictionary<string, string?>
        {
            ["Security:ForwardedHeaders:DirectClientConnections"] = bool.FalseString,
            ["Security:ForwardedHeaders:KnownProxies:0"] = "192.0.2.10"
        };
        await using var factory = PublicWebTestHost.CreateFactory(
            environment: "Production",
            canonicalOrigin: "https://public.example.test",
            configuration: configuration);
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri("/alive", UriKind.Relative), TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
