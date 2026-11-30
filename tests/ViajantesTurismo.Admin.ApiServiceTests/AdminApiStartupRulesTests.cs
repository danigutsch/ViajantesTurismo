using Microsoft.Extensions.Hosting;

namespace ViajantesTurismo.Admin.ApiServiceTests;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
[Trait(SharedKernel.Testing.TestTraitNames.HostName, SharedKernel.Testing.TestTraitValues.TestServerHost)]
public sealed class AdminApiStartupRulesTests
{
    [Fact]
    public async Task Production_host_without_the_signing_key_names_the_setting_in_its_startup_failure()
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create(
            environment: Environments.Production,
            configureConfiguration: configuration =>
            {
                _ = configuration.Remove(AdminApiTestHost.DispositionHistorySigningKeyIdKey);
                _ = configuration.Remove(AdminApiTestHost.DispositionHistorySigningKeyKey);
            });

        // Act
        var failure = Record.Exception(() => factory.CreateClient().Dispose());

        // Assert
        var report = failure.ShouldNotBeNull().ToString();
        report.ShouldContain("Documents:DispositionHistory:Signing requires KeyId and Key", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Production_host_starts_with_a_signing_key()
    {
        // Arrange
        await using var factory = AdminApiTestHost.Create(environment: Environments.Production);
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/alive", UriKind.Relative));

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
