using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using SharedKernel.Testing;
using System.Net;
using ViajantesTurismo.Management.Web;
using ViajantesTurismo.Management.WebTests.Components.Pages.Catalog;
using ViajantesTurismo.Management.WebTests.Infrastructure;

namespace ViajantesTurismo.Management.WebTests;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestScope(TestScope.Integration)]
public sealed class ManagementWebEndpointTests
{
    [Theory]
    [InlineData("/")]
    [InlineData("/catalog/media/images/6db0b8be-e4e8-4500-a398-b44e7709a640/preview/640/jpg")]
    public async Task Management_endpoints_reject_anonymous_requests(string path)
    {
        // Arrange
        using var host = await new HostBuilder()
            .ConfigureWebHost(webBuilder => webBuilder
                .UseTestServer()
                .ConfigureServices(static services => services.AddTestRequestBindingDefaults())
                .ConfigureServices(services =>
                {
                    services.AddAuthentication(AnonymousAuthenticationHandler.SchemeName)
                        .AddScheme<AuthenticationSchemeOptions, AnonymousAuthenticationHandler>(AnonymousAuthenticationHandler.SchemeName, null);
                    services.AddAuthorization();
                    services.AddAntiforgery();
                    services.AddRazorComponents()
                        .AddInteractiveServerComponents();
                })
                .Configure(app =>
                {
                    app.UseRouting();
                    app.UseAuthentication();
                    app.UseAuthorization();
                    app.UseAntiforgery();
                    app.UseEndpoints(static endpoints => endpoints.MapManagementWebEndpoints());
                }))
            .StartAsync(Xunit.TestContext.Current.CancellationToken);
        using var client = host.GetTestClient();

        // Act
        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), Xunit.TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Management_media_preview_forwards_authenticated_request_to_catalog()
    {
        // Arrange
        var imageId = Guid.CreateVersion7();
        using var catalogResponse = new HttpResponseMessage(HttpStatusCode.OK);
        var catalogApi = new FakeCatalogToursApiClient
        {
            Media = new PublicMediaObjectResponse(
                catalogResponse,
                new MemoryStream("image"u8.ToArray()),
                "image/jpeg")
        };
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(
            Xunit.TestContext.Current.CancellationToken,
            catalogApi);
        using var client = host.GetTestClient();

        // Act
        using var response = await client.GetAsync(
            new Uri($"/catalog/media/images/{imageId}/preview/640/jpg", UriKind.Relative),
            Xunit.TestContext.Current.CancellationToken);
        var content = await response.Content.ReadAsByteArrayAsync(Xunit.TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var assertionTarget = response.Content.Headers.ContentType?.MediaType;
        assertionTarget.ShouldNotBeNull().ShouldBe("image/jpeg");
        var assertionTarget1 = response.Headers.CacheControl?.NoStore;
        assertionTarget1.ShouldNotBeNull().ShouldBeTrue();
        response.Headers.GetValues("X-Content-Type-Options").ShouldHaveSingleItem().ShouldBe("nosniff");
        content.ShouldBe("image"u8.ToArray());
        catalogApi.LastMediaId.ShouldBe(imageId);
        catalogApi.LastMediaWidth.ShouldBe(640);
        catalogApi.LastMediaFormat.ShouldBe("jpg");
    }

    [Fact]
    public async Task Management_media_preview_ignores_range_requests_and_disposes_the_upstream_stream_after_the_response()
    {
        // Arrange
        var imageId = Guid.CreateVersion7();
        using var catalogResponse = new HttpResponseMessage(HttpStatusCode.OK);
        var upstreamStream = new MemoryStream("image"u8.ToArray());
        var catalogApi = new FakeCatalogToursApiClient
        {
            Media = new PublicMediaObjectResponse(catalogResponse, upstreamStream, "image/jpeg")
        };
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(
            Xunit.TestContext.Current.CancellationToken,
            catalogApi);
        using var client = host.GetTestClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"/catalog/media/images/{imageId}/preview/640/jpg", UriKind.Relative));
        request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(1, 2);

        // Act
        using var response = await client.SendAsync(request, Xunit.TestContext.Current.CancellationToken);
        var content = await response.Content.ReadAsByteArrayAsync(Xunit.TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.AcceptRanges.ShouldBeEmpty();
        response.Content.Headers.ContentRange.ShouldBeNull();
        content.ShouldBe("image"u8.ToArray());
        upstreamStream.CanRead.ShouldBeFalse();
    }

    [Fact]
    public async Task Management_media_preview_releases_the_upstream_response_when_the_browser_disconnects()
    {
        // Arrange
        var imageId = Guid.CreateVersion7();
        using var upstreamResponse = new ReleaseTrackingResponse();
        var upstreamStream = new BlockingReadStream("i"u8.ToArray(), []);
        var catalogApi = new FakeCatalogToursApiClient
        {
            Media = new PublicMediaObjectResponse(upstreamResponse, upstreamStream, "image/jpeg")
        };
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(
            Xunit.TestContext.Current.CancellationToken,
            catalogApi);
        using var client = host.GetTestClient();
        var response = await client.GetAsync(
            new Uri($"/catalog/media/images/{imageId}/preview/640/jpg", UriKind.Relative),
            HttpCompletionOption.ResponseHeadersRead,
            Xunit.TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStreamAsync(Xunit.TestContext.Current.CancellationToken);
        var firstByte = new byte[1];
        var bytesRead = await body.ReadAsync(firstByte, Xunit.TestContext.Current.CancellationToken);
        bytesRead.ShouldBe(1);

        // Act
        await upstreamStream.Blocked.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);
        response.Dispose();
        await Task.WhenAll(upstreamStream.Disposed, upstreamResponse.Released).WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);

        // Assert
        upstreamStream.BlockedReadCancelled.ShouldBeTrue();
    }

    [Fact]
    public async Task Management_media_preview_returns_non_cacheable_service_unavailable_when_catalog_request_fails()
    {
        // Arrange
        var catalogApi = new FakeCatalogToursApiClient { ThrowOnMediaPreview = true };
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(
            Xunit.TestContext.Current.CancellationToken,
            catalogApi);
        using var client = host.GetTestClient();

        // Act
        using var response = await client.GetAsync(
            new Uri("/catalog/media/images/6db0b8be-e4e8-4500-a398-b44e7709a640/preview/640/jpg", UriKind.Relative),
            Xunit.TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        var assertionTarget = response.Headers.CacheControl?.NoStore;
        assertionTarget.ShouldNotBeNull().ShouldBeTrue();
    }

    [Fact]
    public async Task Management_media_preview_rejects_an_empty_image_identifier_without_calling_catalog()
    {
        // Arrange
        var catalogApi = new FakeCatalogToursApiClient { ThrowOnMediaPreview = true };
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(
            Xunit.TestContext.Current.CancellationToken,
            catalogApi);
        using var client = host.GetTestClient();

        // Act
        using var response = await client.GetAsync(
            new Uri("/catalog/media/images/00000000-0000-0000-0000-000000000000/preview/640/jpg", UriKind.Relative),
            Xunit.TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var assertionTarget = response.Headers.CacheControl?.NoStore;
        assertionTarget.ShouldNotBeNull().ShouldBeTrue();
        catalogApi.LastMediaId.ShouldBeNull();
    }

    [Fact]
    public async Task Robots_txt_disallows_management_crawling()
    {
        // Arrange
        using var host = await new HostBuilder()
            .ConfigureWebHost(webBuilder => webBuilder
                .UseTestServer()
                .ConfigureServices(static services => services.AddTestRequestBindingDefaults())
                .ConfigureServices(services => services
                    .AddRazorComponents()
                    .AddInteractiveServerComponents())
                .Configure(app =>
                {
                    app.UseRouting();
                    app.UseEndpoints(static endpoints => endpoints.MapManagementWebEndpoints());
                }))
            .StartAsync(Xunit.TestContext.Current.CancellationToken);
        using var client = host.GetTestClient();

        // Act
        using var response = await client.GetAsync(new Uri("/robots.txt", UriKind.Relative), Xunit.TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var assertionTarget = response.Content.Headers.ContentType?.MediaType;
        assertionTarget.ShouldNotBeNull().ShouldBe("text/plain");
        var assertionTarget1 = response.Content.Headers.ContentType?.CharSet;
        assertionTarget1.ShouldNotBeNull().ShouldBe("utf-8");
        body.ShouldBe("User-agent: *\nDisallow: /");
    }

    [Fact]
    public async Task Login_rejects_a_backslash_network_path_return_URL()
    {
        // Arrange
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(Xunit.TestContext.Current.CancellationToken);
        using var client = host.GetTestClient();

        // Act
        using var response = await client.GetAsync(
            new Uri("/login?returnUrl=/%5Cattacker.example", UriKind.Relative),
            Xunit.TestContext.Current.CancellationToken);
        var redirectUri = response.Headers.GetValues(RecordingAuthenticationHandler.ChallengeRedirectHeaderName).ShouldHaveSingleItem();

        // Assert
        redirectUri.ShouldBe("/");
    }

    [Theory]
    [InlineData("/%09/attacker.example", "/")]
    [InlineData("/%0A/attacker.example", "/")]
    [InlineData("/%0D/attacker.example", "/")]
    [InlineData("/%09%5Cattacker.example", "/")]
    [InlineData("/catalog/%00tours", "/")]
    [InlineData("//attacker.example", "/")]
    [InlineData("https://attacker.example", "/")]
    [InlineData("/catalog/tours?search=cycling%26page=2", "/catalog/tours?search=cycling&page=2")]
    public async Task Login_only_preserves_local_return_urls_without_control_characters(string input, string expectedRedirect)
    {
        // Arrange
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(Xunit.TestContext.Current.CancellationToken);
        using var client = host.GetTestClient();

        // Act
        using var response = await client.GetAsync(
            new Uri($"/login?returnUrl={input}", UriKind.Relative),
            Xunit.TestContext.Current.CancellationToken);
        var redirectUri = response.Headers.GetValues(RecordingAuthenticationHandler.ChallengeRedirectHeaderName).ShouldHaveSingleItem();

        // Assert
        redirectUri.ShouldBe(expectedRedirect);
    }

    [Theory]
    [InlineData("Admin", HttpStatusCode.OK)]
    [InlineData("Reader", HttpStatusCode.OK)]
    [InlineData("Visitor", HttpStatusCode.Forbidden)]
    public async Task Management_media_preview_admits_only_staff_roles(string role, HttpStatusCode status)
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        using var catalogResponse = new HttpResponseMessage(HttpStatusCode.OK);
        var catalogApi = new FakeCatalogToursApiClient
        {
            Media = new PublicMediaObjectResponse(catalogResponse, new MemoryStream("image"u8.ToArray()), "image/jpeg")
        };
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(ct, catalogApi);
        using var client = host.GetTestClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", role);

        // Act
        using var response = await client.GetAsync(new Uri($"/catalog/media/images/{Guid.CreateVersion7()}/preview/640/jpg", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(status);
    }

    [Fact]
    public async Task Login_declares_the_login_rate_limit_policy()
    {
        // Arrange
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(Xunit.TestContext.Current.CancellationToken);

        // Act
        var login = ManagementWebEndpointTestHost.FindEndpoints(host, "/login").ShouldHaveSingleItem();

        // Assert
        login.Metadata.GetMetadata<Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute>().ShouldNotBeNull().PolicyName.ShouldBe("management-login");
    }

    [Fact]
    public async Task Logout_clears_the_local_session_before_signing_out_of_OIDC()
    {
        // Arrange
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(Xunit.TestContext.Current.CancellationToken);
        using var client = host.GetTestClient();

        // Act
        using var request = await ManagementWebEndpointTestHost.CreateAntiforgeryPost(
            client,
            "/logout",
            Xunit.TestContext.Current.CancellationToken);
        using var response = await client.SendAsync(request, Xunit.TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Found);
        var signOutSchemes = response.Headers.GetValues(RecordingAuthenticationHandler.SignOutSchemeHeaderName).ToArray();

        // Assert
        signOutSchemes.ShouldContain(Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationDefaults.AuthenticationScheme);
        signOutSchemes.ShouldContain(Microsoft.AspNetCore.Authentication.OpenIdConnect.OpenIdConnectDefaults.AuthenticationScheme);
    }

    [Fact]
    public async Task Logout_rejects_requests_without_an_antiforgery_token()
    {
        // Arrange
        using var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(Xunit.TestContext.Current.CancellationToken);
        using var client = host.GetTestClient();

        // Act
        using var response = await client.PostAsync(
            new Uri("/logout", UriKind.Relative),
            content: null,
            Xunit.TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
