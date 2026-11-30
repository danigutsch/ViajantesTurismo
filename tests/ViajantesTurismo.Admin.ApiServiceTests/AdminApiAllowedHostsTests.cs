using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace ViajantesTurismo.Admin.ApiServiceTests;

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
        Action start = () => factory.CreateClient().Dispose();

        // Act
        var failure = start.ShouldThrow<OptionsValidationException>();

        // Assert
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
