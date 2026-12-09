using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SharedKernel.Scheduling;
using ViajantesTurismo.Catalog.Application.Media;

namespace ViajantesTurismo.Catalog.Infrastructure.Media;

/// <summary>Periodically reconciles stored media objects with catalog records and deletes orphans older than the grace period.</summary>
internal sealed class MediaObjectReconciliationHostedService(
    IServiceScopeFactory scopeFactory,
    IMeterFactory meterFactory,
    ILogger<MediaObjectReconciliationHostedService> logger)
    : PollingBackgroundService(logger, MediaObjectReconciliationServiceName, TimeSpan.FromMinutes(5), meterFactory)
{
    private const string MediaObjectReconciliationServiceName = "catalog-media-object-reconciliation";
    private static readonly TimeSpan OrphanGracePeriod = TimeSpan.FromDays(1);

    /// <summary>Runs one reconciliation batch and returns the number of orphan objects deleted.</summary>
    internal async ValueTask<int> RunBatch(CancellationToken ct) => await ExecuteBatch(ct).ConfigureAwait(false);

    protected override async ValueTask<int> ExecuteBatch(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<MediaObjectReconciliationService>();
        var report = await service.Reconcile(deleteOrphans: true, OrphanGracePeriod, ct).ConfigureAwait(false);

        return report.DeletedOrphanObjectKeys.Count;
    }
}
