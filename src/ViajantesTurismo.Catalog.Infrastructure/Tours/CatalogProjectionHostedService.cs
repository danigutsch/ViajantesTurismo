using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SharedKernel.Scheduling;
using ViajantesTurismo.Catalog.Application.Tours;

namespace ViajantesTurismo.Catalog.Infrastructure.Tours;

/// <summary>
/// Polls every five seconds and runs the Catalog projections in a fresh scope.
/// </summary>
/// <param name="scopeFactory">Creates the scope each batch runs in.</param>
/// <param name="meterFactory">Creates the scheduling meter of this host.</param>
/// <param name="logger">Logs the polling service.</param>
internal sealed class CatalogProjectionHostedService(
    IServiceScopeFactory scopeFactory,
    IMeterFactory meterFactory,
    ILogger<CatalogProjectionHostedService> logger)
    : PollingBackgroundService(logger, CatalogProjectionServiceName, TimeSpan.FromSeconds(5), meterFactory)
{
    private const string CatalogProjectionServiceName = "catalog-projections";

    /// <summary>Runs one projection batch and returns the number of items processed.</summary>
    internal async ValueTask<int> RunBatch(CancellationToken ct) => await ExecuteBatch(ct).ConfigureAwait(false);

    protected override async ValueTask<int> ExecuteBatch(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var runner = scope.ServiceProvider.GetRequiredService<CatalogProjectionRunner>();
        return await runner.Project(ct).ConfigureAwait(false);
    }
}
