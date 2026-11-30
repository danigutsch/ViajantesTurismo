using Microsoft.Extensions.Options;

namespace ViajantesTurismo.Catalog.ApiServiceTests;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
[SharedKernel.Testing.TestHost(SharedKernel.Testing.TestHost.TestServer)]
[Collection(CatalogTelemetryGroup.Name)]
public sealed class CatalogApiAllowedHostsTests
{
    [Fact]
    public async Task Production_host_fails_startup_when_allowed_hosts_accepts_every_host()
    {
        // Arrange
        await using var factory = CatalogApiTestHost.Create("Production", configuration => configuration["AllowedHosts"] = "*");
        Action start = () => factory.CreateClient().Dispose();

        // Act
        var failure = start.ShouldThrow<OptionsValidationException>();

        // Assert
        failure.Message.ShouldContain("AllowedHosts", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("catalog.example.test", HttpStatusCode.OK)]
    [InlineData("unlisted.example.test", HttpStatusCode.BadRequest)]
    public async Task Production_host_answers_only_the_listed_hosts(string requestHost, HttpStatusCode expectedStatus)
    {
        // Arrange
        await using var factory = CatalogApiTestHost.Create("Production", configuration => configuration["AllowedHosts"] = "catalog.example.test");
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/alive", UriKind.Relative));
        request.Headers.Host = requestHost;

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expectedStatus);
    }
}
