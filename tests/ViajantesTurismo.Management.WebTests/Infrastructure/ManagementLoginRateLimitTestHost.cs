using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using ViajantesTurismo.Management.Web;

namespace ViajantesTurismo.Management.WebTests.Infrastructure;

/// <summary>Builds an in-memory host of the Management Web endpoints with the production rate limiting registration.</summary>
internal static class ManagementLoginRateLimitTestHost
{
    /// <summary>The configuration key of the sign-in starts one remote address may make per minute.</summary>
    public const string PermitsPerMinuteKey = "Security:RateLimiting:SignIn:PermitsPerMinute";

    /// <summary>Starts the host with the default sign-in limit, or with the given configured value.</summary>
    public static async Task<IHost> Start(CancellationToken ct, string? permitsPerMinute = null)
    {
        return await new HostBuilder()
            .ConfigureAppConfiguration(configuration =>
            {
                if (permitsPerMinute is not null)
                {
                    configuration.AddInMemoryCollection(new Dictionary<string, string?> { [PermitsPerMinuteKey] = permitsPerMinute });
                }
            })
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
    }
}
