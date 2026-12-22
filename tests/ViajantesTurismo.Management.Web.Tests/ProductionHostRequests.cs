using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests;

/// <summary>Requests a caller sends to a production host.</summary>
internal static class ProductionHostRequests
{
    /// <summary>Requests the liveness endpoint, naming <paramref name="requestHost" /> in the <c>Host</c> header.</summary>
    public static async Task<HttpResponseMessage> GetAlive(this ProductionManagementWebTestHost host, string requestHost, CancellationToken ct)
    {
        using var client = host.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/alive", UriKind.Relative));
        request.Headers.Host = requestHost;
        return await client.SendAsync(request, ct);
    }
}
