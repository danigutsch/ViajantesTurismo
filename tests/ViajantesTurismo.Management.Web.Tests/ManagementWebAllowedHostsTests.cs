using System.Net;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class ManagementWebAllowedHostsTests
{
    [Theory]
    [InlineData("")]
    [InlineData("*")]
    [InlineData("management.example.test;*")]
    public async Task Production_host_fails_startup_when_allowed_hosts_accepts_every_host(string allowedHosts)
    {
        // Arrange
        await using var host = new ProductionManagementWebTestHost(allowedHosts);

        // Act
        var failure = host.StartupFailure();

        // Assert
        failure.ShouldRejectTheConfiguration("AllowedHosts");
    }

    [Theory]
    [InlineData("management.example.test", HttpStatusCode.OK)]
    [InlineData("unlisted.example.test", HttpStatusCode.BadRequest)]
    public async Task Production_host_answers_only_the_listed_hosts(string requestHost, HttpStatusCode expectedStatus)
    {
        // Arrange
        await using var host = new ProductionManagementWebTestHost("management.example.test");

        // Act
        using var response = await host.GetAlive(requestHost, Xunit.TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expectedStatus);
    }
}
