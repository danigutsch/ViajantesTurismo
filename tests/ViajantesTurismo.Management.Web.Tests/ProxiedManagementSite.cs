using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Hosting;
using ViajantesTurismo.Management.Web.Components.Pages.Customers.Create;

namespace ViajantesTurismo.Management.Web.Tests;

/// <summary>A started management web host, requiring HTTPS, that is reached over plain HTTP from loopback.</summary>
internal sealed class ProxiedManagementSite : IAsyncDisposable
{
    private readonly WebApplicationFactory<CustomerCreationState> _factory;
    private readonly HttpClient _client;

    private ProxiedManagementSite(WebApplicationFactory<CustomerCreationState> factory)
    {
        _factory = factory;
        _client = new HttpClient(factory.Server.CreateHandler(context => context.Connection.RemoteIpAddress = IPAddress.Loopback))
        {
            BaseAddress = new Uri("http://localhost")
        };
    }

    /// <summary>Starts a site that trusts only the proxy at <paramref name="proxyAddress" />.</summary>
    public static ProxiedManagementSite TrustingProxy(string proxyAddress)
    {
        var configuration = ManagementAuthenticationTestConfiguration.CreateSettings();
        configuration["https_port"] = "443";
        configuration["Security:ForwardedHeaders:KnownProxies:0"] = proxyAddress;
        return new ProxiedManagementSite(WebApplicationTestHost.Create<CustomerCreationState>(
            environment: Environments.Development,
            configuration: configuration));
    }

    /// <summary>Requests the liveness endpoint with a header saying that the original request used HTTPS.</summary>
    public async Task<HttpResponseMessage> GetAliveForwardedAsHttps(CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/alive", UriKind.Relative));
        request.Headers.Add("X-Forwarded-Proto", "https");
        return await _client.SendAsync(request, ct);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }
}
