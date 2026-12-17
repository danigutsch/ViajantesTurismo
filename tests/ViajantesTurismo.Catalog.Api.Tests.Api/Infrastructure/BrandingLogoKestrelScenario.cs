using System.Net.Http.Headers;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.TestHost;
using SharedKernel.MalwareScanning;
using SharedKernel.Testing.Http;
using ViajantesTurismo.UploadWire.Testing;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>Hosts the Branding logo endpoint on the Catalog application's loopback Kestrel server.</summary>
internal sealed class BrandingLogoKestrelScenario : IAsyncDisposable
{
    private const string PngType = "image/png";
    private const string IfMatch = "*";
    private readonly WebApplicationFactory<CatalogApiMarker> root;
    private readonly KestrelTestHost<CatalogApiMarker> host;
    private readonly Uri baseUri;
    private readonly HttpClient client;

    private BrandingLogoKestrelScenario(
        WebApplicationFactory<CatalogApiMarker> root,
        KestrelTestHost<CatalogApiMarker> host,
        RequestLifetimeProbe probe,
        TestBrandingSettingsStore store)
    {
        this.root = root;
        this.host = host;
        baseUri = host.BaseAddress;
        Probe = probe;
        Store = store;
        client = new HttpClient { BaseAddress = host.BaseAddress, Timeout = WireTimeout.Default };
        BrandingApiTestHost.ConfigureAuthenticatedClient(client, "Admin");
    }

    /// <summary>Gets the server-side request observations.</summary>
    public RequestLifetimeProbe Probe
    {
        get;
    }

    private const string LogoUploadTimeoutPolicy = "branding-logo-upload";

    /// <summary>Gets the Branding store used by the endpoint.</summary>
    public TestBrandingSettingsStore Store
    {
        get;
    }

    private string Authorization => client.DefaultRequestHeaders.Authorization?.ToString()
        ?? throw new InvalidOperationException("The Branding client has no authentication token.");

    /// <summary>Starts the Branding endpoint with the supplied scanner and optional body data-rate settings.</summary>
    public static BrandingLogoKestrelScenario Start(
        IMalwareScanner scanner,
        MinDataRate? minimumRate = null,
        TimeSpan? requestTimeout = null)
    {
        var store = TestBrandingSettingsStore.Seeded();
        var probe = new RequestLifetimeProbe(BrandingLogoRequests.ManagementLogoPath);
        var root = BrandingApiTestHost.Create(store);
        var factory = root.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                RequestProbeStartupFilter.Register(services, probe);
                services.Replace(ServiceDescriptor.Singleton(scanner));
                if (requestTimeout is { } timeout)
                {
                    services.Configure<RequestTimeoutOptions>(options => options.AddPolicy(LogoUploadTimeoutPolicy, timeout));
                }
            });
            if (minimumRate is not null)
            {
                builder.ConfigureServices(services =>
                    services.Configure<KestrelServerOptions>(options => options.Limits.MinRequestBodyDataRate = minimumRate));
            }
        });

        var host = KestrelTestHost.StartFromFactory(factory);
        return new BrandingLogoKestrelScenario(root, host, probe, store);
    }

    /// <summary>Sends the raw logo headers with a declared body length and writes the requested prefix.</summary>
    public async Task SendPartialUpload(RawHttpUpload upload, ReadOnlyMemory<byte> body, int bytesToSend, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, new Uri(baseUri, BrandingLogoRequests.ManagementLogoPath))
        {
            Content = new ByteArrayContent([])
        };
        request.Headers.TryAddWithoutValidation("Authorization", Authorization);
        request.Headers.TryAddWithoutValidation("If-Match", IfMatch);
        request.Content.Headers.TryAddWithoutValidation("Content-Type", PngType);
        await upload.Send(request, body, bytesToSend, ct);
    }

    /// <summary>Sends the raw logo headers for a chunked body; the test then sends the chunks.</summary>
    public async Task StartChunkedUpload(RawChunkedHttpUpload upload, CancellationToken ct) =>
        await upload.Start(
            baseUri,
            HttpMethod.Put,
            BrandingLogoRequests.ManagementLogoPath,
            Authorization,
            PngType,
            IfMatch,
            ct);

    /// <summary>Waits for a wire response and aborts the client if the wait is cancelled.</summary>
    public static async Task<string> ReadStatusOrAbort(RawHttpUpload upload, TimeSpan wait, CancellationToken ct)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cancellation.CancelAfter(wait);
        try
        {
            return await upload.ReadStatusLine(cancellation.Token);
        }
        catch (OperationCanceledException)
        {
            upload.Abort();
            throw;
        }
    }

    /// <summary>Starts an authenticated client request and transfers ownership of its content.</summary>
    public PendingBrandingLogoUpload StartUpload(HttpContent content, CancellationToken ct)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, new Uri(BrandingLogoRequests.ManagementLogoPath, UriKind.Relative))
        {
            Content = content,
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(PngType);
        request.Headers.IfMatch.Add(EntityTagHeaderValue.Any);
        return new PendingBrandingLogoUpload(client, request, ct);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        await host.DisposeAsync();
        await root.DisposeAsync();
    }
}
