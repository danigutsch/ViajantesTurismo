using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using SharedKernel.AspNetCore;

namespace ViajantesTurismo.Management.Web.Tests;

/// <summary>A started site whose only behavior besides its endpoint is the management security header middleware.</summary>
internal sealed class ManagementSecurityHeadersSite : IDisposable
{
    private readonly IHost _host;
    private readonly HttpClient _client;

    private ManagementSecurityHeadersSite(IHost host)
    {
        _host = host;
        _client = host.GetTestClient();
    }

    /// <summary>Starts a site that answers 200 and sets no header of its own.</summary>
    public static async Task<ManagementSecurityHeadersSite> Answering(CancellationToken ct, string? environment = null) =>
        await Serving(static context => Results.Ok().ExecuteAsync(context), ct, environment);

    /// <summary>Starts a site whose endpoint behind the middleware is <paramref name="endpoint" />.</summary>
    public static async Task<ManagementSecurityHeadersSite> Serving(RequestDelegate endpoint, CancellationToken ct, string? environment = null)
    {
        var builder = new HostBuilder();
        if (environment is not null)
        {
            builder.UseEnvironment(environment);
        }

        var host = await builder
            .ConfigureWebHost(webBuilder => webBuilder
                .UseTestServer()
                .ConfigureServices(static services => services.AddTestRequestBindingDefaults().AddCspNonce())
                .Configure(app =>
                {
                    app.UseManagementWebSecurityHeaders();
                    app.Run(endpoint);
                }))
            .StartAsync(ct);
        return new ManagementSecurityHeadersSite(host);
    }

    /// <summary>Requests the site root.</summary>
    public async Task<HttpResponseMessage> GetRoot(CancellationToken ct) => await _client.GetAsync(new Uri("/", UriKind.Relative), ct);

    /// <inheritdoc />
    public void Dispose()
    {
        _client.Dispose();
        _host.Dispose();
    }
}
