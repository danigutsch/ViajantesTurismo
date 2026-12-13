using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using SharedKernel.Testing.AspNetCore;

namespace ViajantesTurismo.Admin.Api.Tests.Api;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
[Trait(SharedKernel.Testing.TestTraitNames.HostName, SharedKernel.Testing.TestTraitValues.TestServerHost)]
public sealed class AdminApiAllowedHostsTests
{
    [Fact]
    public async Task Production_host_fails_startup_when_allowed_hosts_accepts_every_host()
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create(
            environment: Environments.Production,
            configureConfiguration: configuration => configuration["AllowedHosts"] = "*");

        // Act
        var failure = factory.StartupFailure();

        // Assert
        _ = failure.ShouldBeOfType<OptionsValidationException>();
        failure.Message.ShouldContain("AllowedHosts", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("admin.example.test", HttpStatusCode.OK)]
    [InlineData("unlisted.example.test", HttpStatusCode.BadRequest)]
    public async Task Production_host_answers_only_the_listed_hosts(string requestHost, HttpStatusCode expectedStatus)
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create(
            environment: Environments.Production,
            configureConfiguration: configuration => configuration["AllowedHosts"] = "admin.example.test");
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/alive", UriKind.Relative));
        request.Headers.Host = requestHost;

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expectedStatus);
    }
}
