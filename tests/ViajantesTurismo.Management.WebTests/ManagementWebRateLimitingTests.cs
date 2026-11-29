using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web;
using ViajantesTurismo.Management.WebTests.Infrastructure;

namespace ViajantesTurismo.Management.WebTests;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[TestScope(TestScope.Integration)]
public sealed class ManagementWebRateLimitingTests
{
    [Fact]
    public async Task Login_rejects_sign_in_starts_over_the_per_address_limit_with_retry_after()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        using var host = await new HostBuilder()
            .ConfigureWebHost(webBuilder => webBuilder
                .UseTestServer()
                .ConfigureServices(static services => services.AddTestRequestBindingDefaults())
                .ConfigureServices(static services =>
                {
                    services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
                        .AddScheme<AuthenticationSchemeOptions, RecordingAuthenticationHandler>(CookieAuthenticationDefaults.AuthenticationScheme, null)
                        .AddScheme<AuthenticationSchemeOptions, RecordingAuthenticationHandler>(OpenIdConnectDefaults.AuthenticationScheme, null);
                    services.AddAuthorization();
                    services.AddAntiforgery();
                    services.AddRazorComponents().AddInteractiveServerComponents();
                    services.AddManagementWebRateLimiting();
                })
                .Configure(static app =>
                {
                    app.UseRouting();
                    app.UseRateLimiter();
                    app.UseAuthentication();
                    app.UseAuthorization();
                    app.UseAntiforgery();
                    app.UseEndpoints(static endpoints => endpoints.MapManagementWebEndpoints());
                }))
            .StartAsync(ct);
        using var client = host.GetTestClient();
        var admitted = new List<HttpStatusCode>();
        for (var attempt = 0; attempt < ManagementWebRateLimiting.LoginPermitLimit; attempt++)
        {
            using var response = await client.GetAsync(new Uri("/login", UriKind.Relative), ct);
            admitted.Add(response.StatusCode);
        }

        // Act
        using var rejected = await client.GetAsync(new Uri("/login", UriKind.Relative), ct);

        // Assert
        admitted.ShouldNotContain(HttpStatusCode.TooManyRequests);
        rejected.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        rejected.Headers.RetryAfter.ShouldNotBeNull();
        rejected.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
    }
}
