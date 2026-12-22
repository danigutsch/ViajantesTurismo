using SharedKernel.MalwareScanning;
using Microsoft.AspNetCore.TestHost;
using SharedKernel.Testing.ObjectStorage;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Application.Tours;
using SharedKernel.Testing.Http;
using ViajantesTurismo.UploadWire.Testing;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>
/// The Catalog tour image upload endpoint on a real loopback Kestrel server, with a recording scanner, fake stores
/// and a probe that observes the request token and the body reads on the server side.
/// </summary>
internal sealed class MediaUploadKestrelScenario : IAsyncDisposable
{
    /// <summary>A valid PNG image of the minimum accepted width.</summary>
    public static readonly byte[] Png = BrandingTestImages.CreateTransparentPng(ContractConstants.MinMediaImageWidth, 160);

    private readonly WebApplicationFactory<CatalogApiMarker> root;
    private readonly KestrelTestHost<CatalogApiMarker> host;

    private MediaUploadKestrelScenario(
        WebApplicationFactory<CatalogApiMarker> root,
        KestrelTestHost<CatalogApiMarker> host,
        Guid tourId,
        RequestLifetimeProbe probe,
        ScanRecorder scans,
        TestPublicMediaImageStore mediaStore,
        InMemoryObjectStore objectStore)
    {
        this.root = root;
        this.host = host;
        BaseUri = host.BaseAddress;
        TourId = tourId;
        Probe = probe;
        Scans = scans;
        MediaStore = mediaStore;
        ObjectStore = objectStore;
        Client = new HttpClient { BaseAddress = host.BaseAddress, Timeout = TimeSpan.FromSeconds(60) };
        CatalogApiTestHost.ConfigureAuthenticatedClient(Client);
    }

    /// <summary>Creates the valid PNG followed by zero bytes, so that the file has the length.</summary>
    public static byte[] PngPaddedTo(long length)
    {
        var image = new byte[length];
        Png.CopyTo(image, 0);
        return image;
    }

    /// <summary>The loopback address of the server.</summary>
    public Uri BaseUri
    {
        get;
    }

    /// <summary>The seeded tour that images are uploaded to.</summary>
    public Guid TourId
    {
        get;
    }

    /// <summary>The upload route of the seeded tour.</summary>
    public string Route => $"/api/v1/catalog/tours/{TourId}/images";

    /// <summary>An authenticated client for the server.</summary>
    public HttpClient Client
    {
        get;
    }

    /// <summary>Server-side observation of the upload request.</summary>
    public RequestLifetimeProbe Probe
    {
        get;
    }

    /// <summary>The scans the upload scanner received.</summary>
    public ScanRecorder Scans
    {
        get;
    }

    /// <summary>The image metadata store the intake persists into.</summary>
    public TestPublicMediaImageStore MediaStore
    {
        get;
    }

    /// <summary>The object store the intake writes originals into.</summary>
    public InMemoryObjectStore ObjectStore
    {
        get;
    }

    /// <summary>Gets the Authorization header value of the client.</summary>
    public string Authorization => Client.DefaultRequestHeaders.Authorization!.ToString();

    /// <summary>Seeds a tour and starts the server.</summary>
    public static async Task<MediaUploadKestrelScenario> Start(Action<IWebHostBuilder>? configureHost = null)
    {
        var tourId = Guid.CreateVersion7();
        var tourStore = new TestCatalogTourReadModelStore();
        await tourStore.UpsertDraft(
            new CatalogTourDraftReadModel(tourId, Guid.CreateVersion7(), "TOUR-UPLOAD", "Upload Tour", "upload-tour", false, 1, TimeProvider.System.GetUtcNow()),
            TestContext.Current.CancellationToken);
        var mediaStore = new TestPublicMediaImageStore();
        var objectStore = MediaObjectStoreTestFactory.Create();
        var probe = new RequestLifetimeProbe($"/tours/{tourId}/images");
        var scans = new ScanRecorder();
        var root = CatalogApiTestHost.Create(tourStore, mediaStore, objectStore);
        var factory = root.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                RequestProbeStartupFilter.Register(services, probe);
                services.Replace(ServiceDescriptor.Singleton<IMalwareScanner>(new RecordingMediaUploadScanner(scans)));
            });
            configureHost?.Invoke(builder);
        });

        var host = KestrelTestHost.StartFromFactory(factory);
        return new MediaUploadKestrelScenario(root, host, tourId, probe, scans, mediaStore, objectStore);
    }

    /// <summary>Builds the multipart form for an image file with alt text.</summary>
    public static async Task<MultipartPayload> Form(byte[] image, CancellationToken ct)
    {
        using var form = new MultipartFormDataContent();
        using var file = MultipartPayload.FilePart(image, "image/png");
        form.Add(file, "file", "tour.png");
        using var altText = new StringContent("Sunset over the mountains");
        form.Add(new StringContent(Guid.CreateVersion7().ToString()), "imageId");
        form.Add(altText, "altText");
        return await MultipartPayload.From(form, ct);
    }

    /// <summary>Uploads the sample image with the identifier, or without one when it is null.</summary>
    public async Task<HttpResponseMessage> Upload(string? imageId, CancellationToken ct)
    {
        using var form = new MultipartFormDataContent();
        form.Add(MultipartPayload.FilePart(Png, "image/png"), "file", "tour.png");
        form.Add(new StringContent("Sunset over the mountains"), "altText");
        if (imageId is not null)
        {
            form.Add(new StringContent(imageId), "imageId");
        }

        return await Client.PostAsync(new Uri(Route, UriKind.Relative), form, ct);
    }

    /// <summary>Returns the number of images persisted for the seeded tour.</summary>
    public async Task<int> PersistedImageCount(CancellationToken ct) => (await MediaStore.ListByTour(TourId, ct)).Count;

    /// <summary>Returns the number of objects written to the object store.</summary>
    public async Task<int> StoredObjectCount(CancellationToken ct) => (await ObjectStore.ListKeys(string.Empty, ct)).Count;

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await host.DisposeAsync();
        await root.DisposeAsync();
    }
}
