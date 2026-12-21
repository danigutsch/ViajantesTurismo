using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using SharedKernel.AspNetCore;

namespace ViajantesTurismo.Catalog.Api.Tests.Api;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
[SharedKernel.Testing.TestHost(SharedKernel.Testing.TestHost.TestServer)]
public sealed class CatalogApiSecurityBaselineTests
{
    [Fact]
    public async Task Catalog_API_allows_configured_CORS_origin()
    {
        // Arrange
        using var probe = await CorsProbe.AllowingOrigin(" https://public.example\u0007 ");

        // Act
        using var response = await probe.GetFromOrigin("https://public.example", TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.GetValues("Access-Control-Allow-Origin").ShouldHaveSingleItem().ShouldBe("https://public.example");
    }

    [Fact]
    public async Task Catalog_API_omits_CORS_headers_for_denied_origins()
    {
        // Arrange
        using var probe = await CorsProbe.AllowingOrigin("https://public.example");

        // Act
        using var response = await probe.GetFromOrigin("https://evil.example", TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.Contains("Access-Control-Allow-Origin").ShouldBeFalse();
    }

    [Fact]
    public async Task Catalog_API_omits_CORS_headers_when_no_origins_are_configured()
    {
        // Arrange
        using var probe = await CorsProbe.AllowingNoOrigin();

        // Act
        using var response = await probe.GetFromOrigin("https://public.example", TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.Contains("Access-Control-Allow-Origin").ShouldBeFalse();
    }

    [Fact]
    public async Task Catalog_public_reads_return_too_many_requests_after_policy_limit()
    {
        // Arrange
        await using var factory = CatalogApiTestHost.Create();
        using var client = factory.CreateClient();

        // Act
        for (var requestNumber = 0; requestNumber < CatalogSecurityBaseline.PublicReadPermitLimit; requestNumber++)
        {
            using var allowedResponse = await client.GetAsync(new Uri("/api/v1/public/catalog/tours/browse/page", UriKind.Relative), TestContext.Current.CancellationToken);
            allowedResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using var limitedResponse = await client.GetAsync(new Uri("/api/v1/public/catalog/tours/browse/page", UriKind.Relative), TestContext.Current.CancellationToken);

        // Assert
        limitedResponse.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Theory]
    [InlineData("PUT", "/api/v1/catalog/tours/1d02ec44-41b5-4d3a-878b-89f53261a803/presentation")]
    [InlineData("POST", "/api/v1/catalog/tours/1d02ec44-41b5-4d3a-878b-89f53261a803/publish")]
    [InlineData("POST", "/api/v1/catalog/tours/1d02ec44-41b5-4d3a-878b-89f53261a803/unpublish")]
    [InlineData("POST", "/api/v1/catalog/tours/1d02ec44-41b5-4d3a-878b-89f53261a803/images")]
    [InlineData("POST", "/api/v1/catalog/media/images/1d02ec44-41b5-4d3a-878b-89f53261a803/accessibility-draft")]
    [InlineData("PUT", "/api/v1/catalog/media/images/1d02ec44-41b5-4d3a-878b-89f53261a803/accessibility-review")]
    [InlineData("PUT", "/api/v1/catalog/public-content/home.hero")]
    public async Task Catalog_mutations_return_too_many_requests_after_policy_limit(string method, string path)
    {
        // Arrange
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(path);
        await using var factory = CatalogApiTestHost.Create();
        using var client = factory.CreateClient();

        // Act
        for (var requestNumber = 0; requestNumber < 20; requestNumber++)
        {
            using var request = CatalogApiMutationRequestFactory.Create(method, path);
            using var allowedResponse = await client.SendAsync(request, TestContext.Current.CancellationToken);
            allowedResponse.StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
        }

        using var limitedRequest = CatalogApiMutationRequestFactory.Create(method, path);
        using var limitedResponse = await client.SendAsync(limitedRequest, TestContext.Current.CancellationToken);

        // Assert
        limitedResponse.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        limitedResponse.ShouldForbidCaching();
    }

    [Fact]
    public void Forwarded_headers_configuration_uses_trusted_proxy_entries()
    {
        // Arrange
        var configuration = ConfigurationRoots.With(("KnownProxies:0", "10.0.0.10"), ("KnownNetworks:0", "10.1.0.0/16"));
        var options = new ForwardedHeadersOptions();

        // Act
        options.ConfigureTrustedForwardedHeaders(configuration);

        // Assert
        options.ForwardedHeaders.ShouldBe(ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);
        options.ForwardLimit.ShouldBe(1);
        options.KnownProxies.ShouldHaveSingleItem().ToString().ShouldBe("10.0.0.10");
        var knownNetwork = options.KnownIPNetworks.ShouldHaveSingleItem();
        knownNetwork.BaseAddress.ToString().ShouldBe("10.1.0.0");
        knownNetwork.PrefixLength.ShouldBe(16);
    }

    [Fact]
    public void Forwarded_headers_configuration_uses_configured_forward_limit()
    {
        // Arrange
        var configuration = ConfigurationRoots.With(("KnownNetworks:0", "10.1.0.0/16"), ("ForwardLimit", "3"));
        var options = new ForwardedHeadersOptions();

        // Act
        options.ConfigureTrustedForwardedHeaders(configuration);

        // Assert
        options.ForwardLimit.ShouldBe(3);
    }

    [Theory]
    [InlineData("not-a-network")]
    [InlineData("10.0.0.0/999")]
    [InlineData("0.0.0.0/0")]
    [InlineData("::/0")]
    public void Forwarded_headers_configuration_rejects_invalid_networks(string network)
    {
        // Arrange
        var configuration = ConfigurationRoots.With(("KnownNetworks:0", network));
        var options = new ForwardedHeadersOptions();

        // Act
        Action action = () => options.ConfigureTrustedForwardedHeaders(configuration);

        var exception = action.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldContain("KnownNetworks", StringComparison.Ordinal);
    }

    [Fact]
    public void Forwarded_headers_configuration_rejects_invalid_proxies()
    {
        // Arrange
        var configuration = ConfigurationRoots.With(("KnownProxies:0", "not-an-ip"));
        var options = new ForwardedHeadersOptions();

        // Act
        Action action = () => options.ConfigureTrustedForwardedHeaders(configuration);

        var exception = action.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldContain("KnownProxies", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Forwarded_headers_apply_trusted_client_ip_before_endpoint_execution()
    {
        // Arrange
        using var host = await new HostBuilder()
            .ConfigureWebHost(webBuilder => webBuilder
                .UseTestServer()
                .ConfigureServices(static services => services.AddTestRequestBindingDefaults())
                .ConfigureServices(services => services.Configure<ForwardedHeadersOptions>(options =>
                {
                    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                    options.KnownProxies.Add(IPAddress.Loopback);
                }))
                .Configure(app =>
                {
                    app.UseForwardedHeaders();
                    app.Run(static context => context.Response.WriteAsync(context.Connection.RemoteIpAddress?.ToString() ?? "missing"));
                }))
            .StartAsync(TestContext.Current.CancellationToken);
        using var client = host.GetTestClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/", UriKind.Relative));
        request.Headers.Add("X-Forwarded-For", "203.0.113.7");
        request.Headers.Add("X-Forwarded-Proto", "https");

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.ShouldBe("203.0.113.7");
    }
}
