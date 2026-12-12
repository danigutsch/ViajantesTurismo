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
        await using var factory = PublicWebTestHost.CreateFactory(
            environment: "Production",
            canonicalOrigin: "https://public.example.test",
            configuration: configuration);
        Action start = () => factory.CreateClient().Dispose();

        // Act
        var failure = start.ShouldThrow<OptionsValidationException>();

        // Assert
        failure.Message.ShouldContain("AllowedHosts", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("public.example.test", HttpStatusCode.OK)]
    [InlineData("unlisted.example.test", HttpStatusCode.BadRequest)]
    public async Task Production_host_answers_only_the_listed_hosts(string requestHost, HttpStatusCode expectedStatus)
    {
        // Arrange
        var configuration = new Dictionary<string, string?> { ["AllowedHosts"] = "public.example.test" };
        await using var factory = PublicWebTestHost.CreateFactory(
            environment: "Production",
            canonicalOrigin: "https://public.example.test",
            configuration: configuration);
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/alive", UriKind.Relative));
        request.Headers.Host = requestHost;

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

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
        await using var factory = PublicWebTestHost.CreateFactory(
            environment: "Production",
            canonicalOrigin: "https://public.example.test",
            configuration: configuration);
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/alive", UriKind.Relative));
        request.Headers.Host = "unlisted.example.test";

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
