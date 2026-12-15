using SharedKernel.ObjectStorage;
using SharedKernel.Testing.Logging;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Testing.Infrastructure;
using ViajantesTurismo.Catalog.Infrastructure.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

/// <summary>Arranges a reconciliation hosted service over in-memory stores for batch tests.</summary>
internal sealed class MediaObjectReconciliationHostedServiceScenario : IAsyncDisposable
{
    private readonly ServiceProvider provider;
    private readonly MediaObjectReconciliationHostedService service;

    private MediaObjectReconciliationHostedServiceScenario(
        ServiceProvider provider,
        InMemoryObjectStore objectStore)
    {
        this.provider = provider;
        ObjectStore = objectStore;
        service = new MediaObjectReconciliationHostedService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetRequiredService<IMeterFactory>(),
            Logger);
    }

    /// <summary>Gets the logger the hosted service reports through.</summary>
    public RecordingLogger<MediaObjectReconciliationHostedService> Logger
    {
        get;
    } = new();

    /// <summary>Gets the in-memory object store the scenario runs against.</summary>
    public InMemoryObjectStore ObjectStore
    {
        get;
    }

    /// <summary>Creates a scenario whose store holds an unreferenced object last modified two days ago.</summary>
    public static async Task<MediaObjectReconciliationHostedServiceScenario> CreateWithOldOrphan()
    {
        var image = PublicMediaImageTestFactory.CreatePendingImage(Guid.CreateVersion7(), 1024);
        var objectStore = MediaObjectStoreTestFactory.Create();
        objectStore.Seed(image.SourceObjectKey, [1], "image/png");
        objectStore.Seed("media/hosted-orphan.jpg", [2], "image/jpeg");
        objectStore.SetLastModified("media/hosted-orphan.jpg", TimeProvider.System.GetUtcNow().AddDays(-2));

        var imageStore = new InMemoryPublicMediaImageStore(image);
        var services = new ServiceCollection();
        services.AddMetrics();
        services.AddScoped<IObjectStore>(_ => objectStore);
        services.AddScoped<IPublicMediaImageStore>(_ => imageStore);
        services.AddScoped<MediaObjectReconciliationService>();

        return new MediaObjectReconciliationHostedServiceScenario(services.BuildServiceProvider(), objectStore);
    }

    /// <summary>Creates a scenario whose store holds an unreferenced object that was just written.</summary>
    public static async Task<MediaObjectReconciliationHostedServiceScenario> CreateWithRecentOrphan()
    {
        var image = PublicMediaImageTestFactory.CreatePendingImage(Guid.CreateVersion7(), 1024);
        var objectStore = MediaObjectStoreTestFactory.Create();
        objectStore.Seed(image.SourceObjectKey, [1], "image/png");
        objectStore.Seed("media/recent-hosted-orphan.jpg", [2], "image/jpeg");

        return Create(image, objectStore);
    }

    /// <summary>Creates a scenario where the pending image's source object is absent from the store.</summary>
    public static MediaObjectReconciliationHostedServiceScenario CreateWithMissingObject()
    {
        var image = PublicMediaImageTestFactory.CreatePendingImage(Guid.CreateVersion7(), 1024);
        return Create(image, MediaObjectStoreTestFactory.Create());
    }

    private static MediaObjectReconciliationHostedServiceScenario Create(PublicMediaImage image, InMemoryObjectStore objectStore)
    {
        var imageStore = new InMemoryPublicMediaImageStore(image);
        var services = new ServiceCollection();
        services.AddMetrics();
        services.AddScoped<IObjectStore>(_ => objectStore);
        services.AddScoped<IPublicMediaImageStore>(_ => imageStore);
        services.AddScoped<MediaObjectReconciliationService>();

        return new MediaObjectReconciliationHostedServiceScenario(services.BuildServiceProvider(), objectStore);
    }

    /// <summary>Runs one reconciliation batch and returns its result.</summary>
    public async ValueTask<int> ExecuteBatch(CancellationToken ct) => await service.RunBatch(ct);

    /// <summary>Disposes the hosted service and its service provider.</summary>
    public async ValueTask DisposeAsync()
    {
        service.Dispose();
        await provider.DisposeAsync();
    }
}
