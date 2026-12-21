using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests;

/// <summary>A started management web host in front of a fake documents API, with one client.</summary>
internal sealed class DocumentProxySite : IDisposable
{
    private readonly IHost _host;

    private DocumentProxySite(IHost host)
    {
        _host = host;
        Client = host.GetTestClient();
    }

    /// <summary>The caller's client; it is an administrator unless started with another role.</summary>
    public HttpClient Client
    {
        get;
    }

    /// <summary>The last result an endpoint returned.</summary>
    public object? EndpointResult
    {
        get;
        private set;
    }

    /// <summary>Starts the host over <paramref name="documentsApi" />.</summary>
    public static async Task<DocumentProxySite> Over(FakeDocumentsApiClient documentsApi, CancellationToken ct, string? role = null)
    {
        DocumentProxySite? site = null;
        var host = await ManagementWebEndpointTestHost.StartWithRecordingAuthentication(
            ct,
            documentsApiClient: documentsApi,
            observeEndpointResult: result => site?.EndpointResult = result);
        site = new DocumentProxySite(host);
        if (role is not null)
        {
            site.Client.DefaultRequestHeaders.Add("X-Test-Role", role);
        }

        return site;
    }

    /// <summary>Starts the host over a documents API whose artifact download fails with <paramref name="failure" />.</summary>
    public static async Task<DocumentProxySite> OverDownloadFailure(Exception failure, CancellationToken ct) =>
        await Over(
            new FakeDocumentsApiClient { DownloadArtifactHandler = (_, _) => Task.FromException<DocumentArtifactResponse?>(failure) },
            ct);

    /// <summary>Requests the download of a document.</summary>
    public async Task<HttpResponseMessage> Download(Guid documentId, CancellationToken ct) => await Client.GetAsync(DownloadPath(documentId), ct);

    /// <summary>The download path of a document.</summary>
    public static Uri DownloadPath(Guid documentId) => new($"/documents/{documentId}/download", UriKind.Relative);

    /// <inheritdoc />
    public void Dispose()
    {
        Client.Dispose();
        _host.Dispose();
    }
}
