using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests;

/// <summary>A started management web host whose disposition history client talks to an in-memory Admin API.</summary>
internal sealed class DispositionExportSite : IDisposable
{
    private readonly HttpClient _admin;
    private readonly IHost _host;

    private DispositionExportSite(HttpClient admin, IHost host)
    {
        _admin = admin;
        _host = host;
        Browser = host.GetTestClient();
    }

    /// <summary>The caller's client; an administrator unless a request names another role.</summary>
    public HttpClient Browser
    {
        get;
    }

    /// <summary>Starts the host over <paramref name="admin" />, which the site disposes.</summary>
    public static async Task<DispositionExportSite> Over(HttpMessageHandler admin, CancellationToken ct)
    {
        var client = new HttpClient(admin) { BaseAddress = new Uri("https://admin.example.test") };
        var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(
            ct, dispositionHistoryApi: new DispositionHistoryApiClient(client));
        return new DispositionExportSite(client, host);
    }

    /// <summary>The export form post a signed-in browser sends, with its antiforgery token.</summary>
    public async Task<HttpRequestMessage> CreateExportPost(string path, string since, CancellationToken ct)
    {
        var request = await ManagementWebEndpointTestHost.CreateAntiforgeryPost(Browser, path, ct);
        request.Content = new FormUrlEncodedContent([new KeyValuePair<string, string>("since", since)]);
        return request;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Browser.Dispose();
        _host.Dispose();
        _admin.Dispose();
    }
}
