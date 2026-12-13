using System.Net;
using Microsoft.Extensions.Options;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class ManagementWebClientAddressTrustTests
{
    [Fact]
    public async Task Production_host_fails_startup_when_nothing_says_where_the_client_address_comes_from()
    {
        // Arrange
        var settings = new Dictionary<string, string?> { ["Security:ForwardedHeaders:DirectClientConnections"] = bool.FalseString };
        await using var host = new ProductionManagementWebTestHost("management.example.test", settings);
        Action start = () => host.CreateClient().Dispose();

        // Act
        var failure = start.ShouldThrow<OptionsValidationException>();

        // Assert
        failure.Message.ShouldContain("management-login", StringComparison.Ordinal);
        failure.Message.ShouldContain("DirectClientConnections", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Production_host_starts_when_a_trusted_proxy_is_configured()
    {
        // Arrange
        var settings = new Dictionary<string, string?>
        {
            ["Security:ForwardedHeaders:DirectClientConnections"] = bool.FalseString,
            ["Security:ForwardedHeaders:KnownProxies:0"] = "192.0.2.10"
        };
        await using var host = new ProductionManagementWebTestHost("management.example.test", settings);
        using var client = host.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/alive", UriKind.Relative));
        request.Headers.Host = "management.example.test";

        // Act
        using var response = await client.SendAsync(request, Xunit.TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
