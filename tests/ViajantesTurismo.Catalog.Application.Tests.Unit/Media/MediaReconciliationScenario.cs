using Microsoft.Extensions.Logging;
using SharedKernel.Testing.Logging;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

/// <summary>
/// Wires the media object reconciliation over an in-memory object store and one pending image whose source object
/// is missing from the store until the scenario stores it.
/// </summary>
internal sealed class MediaReconciliationScenario
{
    private ILogger<MediaObjectReconciliationService>? logger;
    private MediaObjectReconciliationService? service;

    /// <summary>Gets the pending image the image store references.</summary>
    internal PublicMediaImage Image { get; } = PublicMediaImageTestFactory.CreatePendingImage(Guid.CreateVersion7(), 1024);

    /// <summary>Gets the object store that is reconciled against the image store.</summary>
    internal InMemoryObjectStore ObjectStore { get; } = MediaObjectStoreTestFactory.Create();

    /// <summary>Gets the reconciliation under test, built from the collaborators as they are at the first read.</summary>
    internal MediaObjectReconciliationService Service =>
        service ??= new MediaObjectReconciliationService(ObjectStore, new InMemoryPublicMediaImageStore(Image), logger: logger);

    /// <summary>Reports the reconciliation's log records to the logger.</summary>
    internal void LogsTo(RecordingLogger<MediaObjectReconciliationService> target) => logger = target;

    /// <summary>Stores the source object the image references.</summary>
    internal void StoresSourceObject() => ObjectStore.Seed(Image.SourceObjectKey, [1], "image/png");

    /// <summary>Stores an object no image references, just written.</summary>
    internal void StoresOrphan(string objectKey) => ObjectStore.Seed(objectKey, [2], "image/jpeg");

    /// <summary>Stores an object no image references, last modified two days ago.</summary>
    internal void StoresOldOrphan(string objectKey)
    {
        StoresOrphan(objectKey);
        ObjectStore.SetLastModified(objectKey, TimeProvider.System.GetUtcNow().AddDays(-2));
    }
}
