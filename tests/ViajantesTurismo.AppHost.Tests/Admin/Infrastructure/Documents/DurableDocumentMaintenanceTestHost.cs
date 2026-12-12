using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SharedKernel.Scheduling;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

/// <summary>Owns the lifetime of the application host used for durable maintenance tests.</summary>
internal sealed class DurableDocumentMaintenanceTestHost(IHost host) : IAsyncDisposable
{
    // The host's meter factory is the scope of every meter it creates. It outlives the host here: the factory then has disposed
    // its meters, so a later read observes nothing. The host's service provider owns the factory.
    private readonly object meterScope = host.Services.GetRequiredService<IMeterFactory>();

    /// <summary>Starts the application's registered maintenance worker.</summary>
    internal async Task Start(CancellationToken ct) => await host.StartAsync(ct);

    /// <summary>Collects the current batch-age gauge of this host for the requested stable service label.</summary>
    /// <remarks>
    /// The maintenance worker creates its scheduling meter through the host's <see cref="IMeterFactory"/>, so the listener reads only
    /// the meters whose scope is that factory and never the drains of another host in the process.
    /// </remarks>
    internal double[] ReadBatchAges(string serviceName)
    {
        using var listener = new MeterListener();
        var durations = new List<double>();
        listener.InstrumentPublished = (instrument, recorder) =>
        {
            if (ReferenceEquals(instrument.Meter.Scope, meterScope)
                && instrument.Meter.Name == SchedulingTelemetry.Name
                && instrument.Name == SchedulingTelemetry.MetricPollingBatchActiveDuration)
            {
                recorder.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<double>((_, value, tags, _) =>
        {
            foreach (var tag in tags)
            {
                if (tag.Key == SchedulingTelemetry.TagServiceName && Equals(tag.Value, serviceName))
                {
                    durations.Add(value);
                }
            }
        });
        listener.Start();
        listener.RecordObservableInstruments();
        return [.. durations];
    }

    /// <summary>Stops the application's jobs and then disposes the host.</summary>
    public async ValueTask DisposeAsync()
    {
        try
        {
            await host.StopAsync(CancellationToken.None);
        }
        finally
        {
            host.Dispose();
        }
    }
}
