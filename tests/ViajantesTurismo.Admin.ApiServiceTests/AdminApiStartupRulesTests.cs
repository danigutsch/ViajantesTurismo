using Microsoft.Extensions.Hosting;

namespace ViajantesTurismo.Admin.ApiServiceTests;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
[Trait(SharedKernel.Testing.TestTraitNames.HostName, SharedKernel.Testing.TestTraitValues.TestServerHost)]
public sealed class AdminApiStartupRulesTests
{
    private const string AllowedHostsKey = "AllowedHosts";
    private const string DirectClientConnectionsKey = "Security:ForwardedHeaders:DirectClientConnections";

    [Fact]
    public async Task Production_host_without_any_required_setting_names_all_three_in_one_startup_failure()
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create(
            environment: Environments.Production,
            configureConfiguration: configuration =>
            {
                _ = configuration.Remove(AllowedHostsKey);
                _ = configuration.Remove(DirectClientConnectionsKey);
                _ = configuration.Remove(AdminApiTestHost.DispositionHistorySigningKeyIdKey);
                _ = configuration.Remove(AdminApiTestHost.DispositionHistorySigningKeyKey);
            });

        // Act
        var failure = Record.Exception(() => factory.CreateClient().Dispose());

        // Assert
        var report = failure.ShouldNotBeNull().ToString();
        report.ShouldContain("AllowedHosts", StringComparison.Ordinal);
        report.ShouldContain("DirectClientConnections", StringComparison.Ordinal);
        report.ShouldContain("Documents:DispositionHistory:Signing requires KeyId and Key", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Production_host_starts_with_a_host_list_a_trusted_proxy_and_a_signing_key()
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create(
            environment: Environments.Production,
            configureConfiguration: configuration =>
            {
                configuration[AllowedHostsKey] = "admin.example.test";
                _ = configuration.Remove(DirectClientConnectionsKey);
                configuration["Security:ForwardedHeaders:KnownProxies:0"] = "192.0.2.10";
            });
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/alive", UriKind.Relative));
        request.Headers.Host = "admin.example.test";

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
