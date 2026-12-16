using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SharedKernel.Testing.Metrics;
using ViajantesTurismo.Admin.Infrastructure.Documents;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

/// <summary>Owns one document operation telemetry instance with captures of its metrics and activities.</summary>
internal sealed class DocumentOperationTelemetryScenario : IDisposable
{
    private readonly ServiceProvider provider;
    private readonly ActivityListener? listener;
    private readonly List<Activity> activities = [];

    /// <summary>Creates the telemetry, optionally sampling the activities of its own trace source.</summary>
    public DocumentOperationTelemetryScenario(bool traced = true)
    {
        var services = new ServiceCollection();
        services.AddMetrics();
        provider = services.BuildServiceProvider();
        var meterFactory = provider.GetRequiredService<IMeterFactory>();
        Telemetry = new DocumentOperationTelemetry(meterFactory, NullLogger<DocumentOperationTelemetry>.Instance);
        Metrics = MeterCollector.Attach(meterFactory, instrumentFilter: static instrument => instrument.Name == "admin.document.operation");
        if (traced)
        {
            listener = new ActivityListener
            {
                ShouldListenTo = source => ReferenceEquals(source, Telemetry.Source),
                Sample = static (ref _) => ActivitySamplingResult.AllData,
                ActivityStopped = activities.Add
            };
            ActivitySource.AddActivityListener(listener);
        }
    }

    /// <summary>The telemetry under test.</summary>
    public DocumentOperationTelemetry Telemetry
    {
        get;
    }

    /// <summary>The counter increments recorded by this telemetry.</summary>
    public MeterCollector Metrics
    {
        get;
    }

    /// <summary>The completed activities of this telemetry's trace source.</summary>
    public IReadOnlyList<Activity> Activities => activities;

    /// <summary>Returns the operation and outcome tags of the single recorded counter increment.</summary>
    public (string? Operation, string? Outcome) SingleMeasurement()
    {
        var (_, count, tags) = Metrics.Measurements.ShouldHaveSingleItem();
        count.ShouldBe(1);
        return (
            tags.Single(tag => tag.Key == "document.operation").Value as string,
            tags.Single(tag => tag.Key == "document.outcome").Value as string);
    }

    /// <summary>Stops the captures and disposes the telemetry.</summary>
    public void Dispose()
    {
        listener?.Dispose();
        Metrics.Dispose();
        Telemetry.Dispose();
        provider.Dispose();
    }
}
