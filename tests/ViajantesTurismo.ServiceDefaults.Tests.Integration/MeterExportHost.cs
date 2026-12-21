using System.Collections.Concurrent;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;

namespace ViajantesTurismo.ServiceDefaults.Tests.Integration;

/// <summary>A host with the application defaults that exports its measurements to an in-memory collection.</summary>
internal sealed class MeterExportHost : IDisposable
{
    private readonly ConcurrentQueue<string> exportedMetricNames = new();
    private readonly HostDefaults host;
    private readonly MeterProvider meterProvider;

    /// <summary>Builds the host; create the meters under test before it so the host can see them.</summary>
    public MeterExportHost()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"] = string.Empty;
        HostDefaults.Add(builder);
        builder.Services.AddOpenTelemetry().WithMetrics(metrics =>
            metrics.AddReader(new PeriodicExportingMetricReader(new CollectingMetricExporter(exportedMetricNames))));
        host = HostDefaults.Build(builder);
        meterProvider = host.MeterProvider;
    }

    /// <summary>Gets the names of the metrics exported so far.</summary>
    public IReadOnlyCollection<string> ExportedMetricNames => exportedMetricNames;

    /// <summary>Exports the measurements recorded so far.</summary>
    public void Flush() => meterProvider.ForceFlush();

    /// <inheritdoc />
    public void Dispose() => host.Dispose();
}
