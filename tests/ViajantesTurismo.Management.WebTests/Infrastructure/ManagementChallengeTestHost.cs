using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using ViajantesTurismo.Management.Web;

namespace ViajantesTurismo.Management.WebTests.Infrastructure;

/// <summary>Builds an in-memory host that uses the real Management Web authentication registration.</summary>
internal static class ManagementChallengeTestHost
{
    /// <summary>The path of a route that the fallback policy protects.</summary>
    public const string ProtectedPath = "/customers";

    /// <summary>The path of a route that admits anonymous requests.</summary>
    public const string AnonymousPath = "/open";

    /// <summary>
    /// Starts a host with the production authentication and rate limiting registrations, one protected route and one
    /// anonymous route. No request of these tests reaches the identity provider or the security database.
    /// </summary>
    public static async Task<IHost> Start(CancellationToken ct)
    {
        var configuration = ManagementAuthenticationTestConfiguration.Create();
        var environment = new TestHostEnvironment("ViajantesTurismo.Management.WebTests") { EnvironmentName = Environments.Development };
        return await new HostBuilder()
            .ConfigureWebHost(webBuilder => webBuilder
                .UseTestServer()
                .ConfigureServices(services =>
                {
                    services.AddTestRequestBindingDefaults();
                    services.AddRouting();
                    services.AddManagementAuthentication(configuration, environment);
                    services.AddManagementWebRateLimiting();
                })
                .Configure(static app =>
                {
                    app.UseRouting();
                    app.UseRateLimiter();
                    app.UseAuthentication();
                    app.UseAuthorization();
                    app.UseEndpoints(static endpoints =>
                    {
                        endpoints.MapGet(ProtectedPath, static () => Results.Ok());
                        endpoints.MapGet(AnonymousPath, static () => Results.Ok()).AllowAnonymous();
                    });
                }))
            .StartAsync(ct);
    }
}
