using ViajantesTurismo.Management.Web;

namespace ViajantesTurismo.HostedTests.Admin.Api.ApiClients;

/// <summary>Sends requests to the hosted Admin API through the handler that Management Web puts on every outbound client.</summary>
internal static class ConflictCodeClient
{
    /// <summary>Creates a client with the address and the credentials of the fixture client.</summary>
    public static HttpClient Create(HttpClient fixtureClient)
    {
        var client = new HttpClient(new ConflictCodeHandler { InnerHandler = new HttpClientHandler() }) { BaseAddress = fixtureClient.BaseAddress };
        client.DefaultRequestHeaders.Authorization = fixtureClient.DefaultRequestHeaders.Authorization;
        return client;
    }
}
