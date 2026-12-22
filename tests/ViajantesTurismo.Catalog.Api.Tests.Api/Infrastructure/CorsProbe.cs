using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>A minimal host that applies only the Catalog CORS policy to a request that always succeeds.</summary>
internal sealed class CorsProbe : IDisposable
{
    private readonly IHost host;
    private readonly HttpClient client;

    private CorsProbe(IHost host)
    {
        this.host = host;
        client = host.GetTestClient();
    }

    /// <summary>Starts with the origin configured as the only allowed origin.</summary>
    public static async Task<CorsProbe> AllowingOrigin(string origin) =>
        await Start(ConfigurationRoots.With(("Security:Cors:AllowedOrigins:0", origin)));

    /// <summary>Starts with no allowed origin configured.</summary>
    public static async Task<CorsProbe> AllowingNoOrigin() => await Start(ConfigurationRoots.With());

    /// <summary>Sends a request that names the origin.</summary>
    public async Task<HttpResponseMessage> GetFromOrigin(string origin, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/", UriKind.Relative));
        request.Headers.Add("Origin", origin);
        return await client.SendAsync(request, ct);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        client.Dispose();
        host.Dispose();
    }

    private static async Task<CorsProbe> Start(IConfiguration configuration)
    {
        var host = await new HostBuilder()
            .ConfigureWebHost(webBuilder => webBuilder
                .UseTestServer()
                .ConfigureServices(static services => services.AddTestRequestBindingDefaults())
                .ConfigureServices(services => services.AddCatalogSecurityBaseline(configuration))
                .Configure(app =>
                {
                    app.UseCors(CatalogSecurityBaseline.CorsPolicyName);
                    app.Run(static context => Results.Ok().ExecuteAsync(context));
                }))
            .StartAsync(TestContext.Current.CancellationToken);
        return new CorsProbe(host);
    }
}
