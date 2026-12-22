namespace ViajantesTurismo.Public.Web.Tests.Hosting;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class ForwardedHeadersHostTests
{
    [Fact]
    public async Task Trusted_loopback_forwarded_https_request_avoids_https_redirect()
    {
        // Arrange
        var configuration = new Dictionary<string, string?>
        {
            ["https_port"] = "443",
            ["Security:ForwardedHeaders:KnownProxies:0"] = "127.0.0.1"
        };
        await using var site = PublicSite.Start(configuration: configuration);
        // Act
        using var response = await site.GetForwardedFromHttps("/alive", IPAddress.Loopback);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Configured_untrusted_loopback_forwarded_https_request_remains_redirected()
    {
        // Arrange
        var configuration = new Dictionary<string, string?>
        {
            ["https_port"] = "443",
            ["Security:ForwardedHeaders:KnownProxies:0"] = "192.0.2.1"
        };
        await using var site = PublicSite.Start(configuration: configuration);
        // Act
        using var response = await site.GetForwardedFromHttps("/alive", IPAddress.Loopback);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.TemporaryRedirect);
    }

    [Fact]
    public async Task Global_forwarding_switch_without_trusted_proxies_does_not_trust_remote_clients()
    {
        // Arrange
        var configuration = new Dictionary<string, string?>
        {
            ["https_port"] = "443",
            ["ForwardedHeaders_Enabled"] = bool.TrueString
        };
        await using var site = PublicSite.Start(configuration: configuration);
        // Act
        using var response = await site.GetForwardedFromHttps("/alive", IPAddress.Parse("203.0.113.10"));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.TemporaryRedirect);
    }
}
