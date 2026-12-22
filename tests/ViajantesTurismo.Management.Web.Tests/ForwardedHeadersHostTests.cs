using System.Net;
using SharedKernel.Testing;

namespace ViajantesTurismo.Management.Web.Tests;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[Trait(TestTraitNames.HostName, TestTraitValues.TestServerHost)]
[TestScope(TestScope.Integration)]
public sealed class ForwardedHeadersHostTests
{
    [Fact]
    public async Task Trusted_loopback_forwarded_https_request_avoids_https_redirect()
    {
        // Arrange
        await using var site = ProxiedManagementSite.TrustingProxy("127.0.0.1");

        // Act
        using var response = await site.GetAliveForwardedAsHttps(Xunit.TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Configured_untrusted_loopback_forwarded_https_request_remains_redirected()
    {
        // Arrange
        await using var site = ProxiedManagementSite.TrustingProxy("192.0.2.1");

        // Act
        using var response = await site.GetAliveForwardedAsHttps(Xunit.TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.TemporaryRedirect);
    }
}
