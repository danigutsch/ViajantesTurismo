using Microsoft.Extensions.Options;

namespace ViajantesTurismo.Public.Web.Tests.Hosting;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class PublicWebAllowedHostsTests
{
    [Theory]
    [InlineData("")]
    [InlineData("*")]
    [InlineData("public.example.test;*")]
    public async Task Production_host_fails_startup_when_allowed_hosts_accepts_every_host(string allowedHosts)
    {
        // Arrange
        var configuration = new Dictionary<string, string?> { ["AllowedHosts"] = allowedHosts };
        await using var site = PublicSite.InProduction(configuration);

        // Act
        var failure = site.Factory.StartupFailure();

        // Assert
        _ = failure.ShouldBeOfType<OptionsValidationException>();
        failure.Message.ShouldContain("AllowedHosts", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("public.example.test", HttpStatusCode.OK)]
    [InlineData("unlisted.example.test", HttpStatusCode.BadRequest)]
    public async Task Production_host_answers_only_the_listed_hosts(string requestHost, HttpStatusCode expectedStatus)
    {
        // Arrange
        var configuration = new Dictionary<string, string?> { ["AllowedHosts"] = "public.example.test" };
        await using var site = PublicSite.InProduction(configuration);

        // Act
        using var response = await site.GetAsHost("/alive", requestHost);

        // Assert
        response.StatusCode.ShouldBe(expectedStatus);
    }

    [Fact]
    public async Task Production_host_starts_with_any_host_when_the_wildcard_is_acknowledged()
    {
        // Arrange
        var configuration = new Dictionary<string, string?>
        {
            ["AllowedHosts"] = "*",
            ["Security:HostFiltering:AllowAnyHost"] = bool.TrueString
        };
        await using var site = PublicSite.InProduction(configuration);

        // Act
        using var response = await site.GetAsHost("/alive", "unlisted.example.test");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
