using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using SharedKernel.Testing.AspNetCore;
using ViajantesTurismo.Public.Web.Components;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.HostedTests.Admin.System.PublicVisitors;

/// <summary>
/// A second Public Web replica in the test process, wired like the stack's own Public Web process: the same Redis quota store
/// and the stack's Catalog API.
/// </summary>
/// <remarks>
/// The stack keeps one Public Web process. With Aspire replicas, the endpoint proxy chooses the replica of each connection, so a
/// test could not send a request to a chosen replica, and every request reaching one replica would still pass the shared
/// allowance check. Two replicas on the shared System stack would also run a second Public Web for every System test.
/// </remarks>
internal sealed class InProcessPublicWebReplica : IAsyncDisposable
{
    private readonly WebApplicationFactory<App> host;

    /// <summary>Starts the replica against the given Redis connection string and Catalog API endpoint.</summary>
    public InProcessPublicWebReplica(string cacheConnectionString, Uri catalogApiEndpoint)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cacheConnectionString);
        ArgumentNullException.ThrowIfNull(catalogApiEndpoint);

        host = WebApplicationTestHost.Create<App>(
            "Development",
            null,
            null,
            new Dictionary<string, string?>
            {
                [$"ConnectionStrings:{ResourceNames.Cache}"] = cacheConnectionString,
                [$"services:{ResourceNames.CatalogApi}:http:0"] = catalogApiEndpoint.GetLeftPart(UriPartial.Authority),
                ["PublicWeb:Sitemap:CanonicalOrigin"] = "https://public.test",
            });
    }

    /// <summary>Creates a client whose requests reach the replica from loopback, the trusted proxy that stands in for the ingress.</summary>
    public HttpClient CreateIngressClient() =>
        new(host.Server.CreateHandler(context => context.Connection.RemoteIpAddress = IPAddress.Loopback))
        {
            BaseAddress = new Uri("https://public.test")
        };

    /// <inheritdoc />
    public ValueTask DisposeAsync() => host.DisposeAsync();
}
