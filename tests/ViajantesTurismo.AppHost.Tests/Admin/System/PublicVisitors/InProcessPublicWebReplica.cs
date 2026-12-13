using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SharedKernel.AspNetCore.RateLimiting;
using SharedKernel.IntegrationTesting;
using SharedKernel.Testing.AspNetCore;
using ViajantesTurismo.Public.Web.Components;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.AppHost.Tests.Admin.System.PublicVisitors;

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

    /// <summary>
    /// Waits until the replica's shared rate-limit store answers from Redis. The store connects on its first decision and counts
    /// that connection in its 250 millisecond budget, so a slow first connection would send that decision to the process-local window.
    /// </summary>
    public async Task WaitForSharedStore(CancellationToken ct)
    {
        var store = host.Services.GetRequiredService<ISharedFixedWindowStore>();
        var key = $"hosted-test:warm-up:{Guid.CreateVersion7():N}";
        _ = await Eventually.Until(
            async ct =>
            {
                try
                {
                    _ = await store.Increment(key, 0, TimeSpan.FromSeconds(1), ct);
                    return "connected";
                }
                catch (SharedFixedWindowStoreUnavailableException)
                {
                    return null;
                }
            },
            TimeSpan.FromSeconds(30),
            ct);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync() => await host.DisposeAsync();
}
