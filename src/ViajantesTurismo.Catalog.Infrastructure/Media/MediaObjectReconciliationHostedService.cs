using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SharedKernel.Scheduling;
using ViajantesTurismo.Catalog.Application.Media;

namespace ViajantesTurismo.Catalog.Infrastructure.Media;

/// <summary>
/// Periodically reconciles stored media objects with catalog records and only reports the differences. It never deletes: unattended
/// deletion stays off until claim and recheck protection exists, so orphans are removed only by an explicit run of
/// <see cref="MediaObjectReconciliationService"/> with deletion enabled.
/// </summary>
internal sealed partial class MediaObjectReconciliationHostedService(
    IServiceScopeFactory scopeFactory,
    IMeterFactory meterFactory,
    ILogger<MediaObjectReconciliationHostedService> logger)
    : PollingBackgroundService(logger, MediaObjectReconciliationServiceName, TimeSpan.FromMinutes(5), meterFactory)
{
    private const string MediaObjectReconciliationServiceName = "catalog-media-object-reconciliation";

    /// <summary>
    /// Runs one report-only reconciliation batch and returns zero, because the batch deletes nothing and so leaves no work for a polling drain.
    /// </summary>
    internal async ValueTask<int> RunBatch(CancellationToken ct) => await ExecuteBatch(ct).ConfigureAwait(false);

    protected override async ValueTask<int> ExecuteBatch(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<MediaObjectReconciliationService>();
        var report = await service.Reconcile(deleteOrphans: false, ct).ConfigureAwait(false);
        if (report.MissingObjectKeys.Count > 0 || report.OrphanObjectKeys.Count > 0)
        {
            LogReported(logger, report.MissingObjectKeys.Count, report.OrphanObjectKeys.Count);
        }

        return 0;
    }

    [LoggerMessage(1, LogLevel.Warning, "Media object reconciliation reported {MissingCount} missing, {OrphanCount} orphan objects; nothing was deleted.")]
    private static partial void LogReported(ILogger logger, int missingCount, int orphanCount);
}
