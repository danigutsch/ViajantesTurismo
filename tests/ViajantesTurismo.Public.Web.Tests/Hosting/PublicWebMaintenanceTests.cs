using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Public.Web.Tests.Hosting;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class PublicWebMaintenanceTests
{
    [Fact]
    public async Task Maintenance_serves_an_uncacheable_page_before_the_usual_redirects()
    {
        // Arrange
        await using var site = PublicSite.InMaintenance();
        site.WithoutFollowingRedirects();

        // Act
        using var response = await site.Get("/");

        // Assert
        response.ShouldBeUnavailableAndNotStored();
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("text/html");
        response.Text.ShouldContain("<h1>Scheduled maintenance</h1>", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/health", HttpStatusCode.ServiceUnavailable, "Unhealthy")]
    [InlineData("/alive", HttpStatusCode.OK, "Healthy")]
    public async Task Maintenance_fails_readiness_and_preserves_liveness(string path, HttpStatusCode expected, string status)
    {
        // Arrange
        await using var site = PublicSite.InMaintenance();

        // Act
        using var response = await site.Get(path);

        // Assert
        response.StatusCode.ShouldBe(expected);
        response.Text.ShouldBe(status);
    }

    [Fact]
    public async Task An_invalid_maintenance_switch_stops_host_startup()
    {
        // Arrange
        await using var factory = PublicWebTestHost.CreateFactory(configuration: new Dictionary<string, string?>
        {
            [HttpMaintenanceConfiguration.EnabledKey] = "invalid"
        });

        // Act
        var error = factory.StartupFailure();

        // Assert
        _ = error.ShouldBeOfType<InvalidOperationException>();
        error.Message.ShouldContain(HttpMaintenanceConfiguration.EnabledKey, StringComparison.Ordinal);
    }
}
