using SharedKernel.ObjectStorage;
using Microsoft.Extensions.Logging;

namespace ViajantesTurismo.Catalog.Application.Media;

/// <summary>
/// Reconciles media metadata references with object storage inventory.
/// </summary>
public sealed partial class MediaObjectReconciliationService(
    IObjectStore objectStore,
    IPublicMediaImageStore imageStore,
    TimeProvider? timeProvider = null,
    ILogger<MediaObjectReconciliationService>? logger = null)
{
    private const string DefaultPrefix = "media/";

    private readonly ObjectOrphanSweeper sweeper = new(objectStore, timeProvider ?? TimeProvider.System);

    /// <summary>
    /// Builds a reconciliation report and optionally deletes confirmed orphan objects.
    /// </summary>
    /// <param name="deleteOrphans">Whether to delete stored objects that have no metadata reference.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The reconciliation report.</returns>
    public async ValueTask<MediaObjectReconciliationReport> Reconcile(bool deleteOrphans, CancellationToken ct)
    {
        return await Reconcile(deleteOrphans, TimeSpan.Zero, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Builds a reconciliation report and optionally deletes confirmed orphan objects older than a grace period.
    /// </summary>
    /// <param name="deleteOrphans">Whether to delete stored objects that have no metadata reference.</param>
    /// <param name="orphanGracePeriod">The minimum orphan age before deletion.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The reconciliation report.</returns>
    public async ValueTask<MediaObjectReconciliationReport> Reconcile(bool deleteOrphans, TimeSpan orphanGracePeriod, CancellationToken ct)
    {
        var referencedKeys = await imageStore.ListReferencedObjectKeys(ct).ConfigureAwait(false);
        var sweep = await sweeper.Sweep(DefaultPrefix, referencedKeys, deleteOrphans, orphanGracePeriod, ct).ConfigureAwait(false);
        var missing = sweep.MissingObjectKeys;
        var orphans = sweep.OrphanObjectKeys;
        var deleted = sweep.DeletedOrphanObjectKeys;
        foreach (var failure in sweep.DeleteFailures)
        {
            RecordDeleteFailure(failure);
        }

        CatalogTelemetry.MediaObjectReconciliationObjects.Add(orphans.Count, CreateTags(CatalogTelemetry.OutcomeSuccess, "orphan"));
        CatalogTelemetry.MediaObjectReconciliationObjects.Add(deleted.Count, CreateTags(CatalogTelemetry.OutcomeSuccess, "delete"));
        CatalogTelemetry.MediaObjectReconciliationObjects.Add(missing.Count, CreateTags(CatalogTelemetry.OutcomeSuccess, "missing"));

        return new MediaObjectReconciliationReport(missing, orphans, deleted, [.. sweep.DeleteFailures.Select(static failure => failure.ObjectKey)]);
    }

    private static KeyValuePair<string, object?>[] CreateTags(string outcome, string operation) =>
    [
        new(CatalogTelemetry.TagOutcome, outcome),
        new(CatalogTelemetry.TagMediaObjectReconciliationOperation, operation)
    ];

    private void RecordDeleteFailure(ObjectDeleteFailure failure)
    {
        if (logger is not null)
        {
            LogDeleteFailed(logger, failure.FailureType);
        }

        CatalogTelemetry.MediaObjectReconciliationObjects.Add(1, CreateTags(CatalogTelemetry.OutcomeError, "delete"));
    }

    [LoggerMessage(1, LogLevel.Warning, "Failed to delete orphan media object during reconciliation. Failure type: {FailureType}.")]
    private static partial void LogDeleteFailed(ILogger logger, string failureType);
}
