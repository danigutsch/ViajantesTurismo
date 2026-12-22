using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

/// <summary>Records the Catalog activities and metric names that one test's tour stream update emits under a fresh root activity.</summary>
internal sealed class CatalogTourStreamTelemetryCapture : IDisposable
{
    private readonly ConcurrentQueue<Activity> stoppedActivities = new();
    private readonly ConcurrentQueue<string> measurements = new();
    private readonly ActivityListener activityListener;
    private readonly MeterListener meterListener;
    private readonly Activity rootActivity;

    /// <summary>Starts listening to the Catalog activity source and meter and opens the root activity.</summary>
    public CatalogTourStreamTelemetryCapture()
    {
        activityListener = CatalogTelemetryTestsHelpers.CreateActivityListener(stoppedActivities);
        meterListener = CatalogTelemetryTestsHelpers.CreateMeterListener(measurements);
        rootActivity = CatalogTelemetryTestsHelpers.StartRootActivity();
    }

    /// <summary>Returns the one stopped tour stream update activity under the root activity.</summary>
    public Activity TourStreamUpdateActivity() =>
        CatalogTelemetryTestsHelpers.SingleActivity(stoppedActivities, rootActivity, CatalogTelemetry.ActivityTourStreamUpdate);

    /// <summary>Requires that the instrument recorded at least one measurement.</summary>
    /// <param name="instrumentName">The name of the instrument.</param>
    public void ShouldHaveMeasured(string instrumentName) =>
        measurements.ShouldContain(instrumentName, StringComparer.Ordinal);

    /// <summary>Requires that the instrument recorded no measurement.</summary>
    /// <param name="instrumentName">The name of the instrument.</param>
    public void ShouldNotHaveMeasured(string instrumentName) =>
        measurements.ShouldNotContain(instrumentName, StringComparer.Ordinal);

    /// <inheritdoc />
    public void Dispose()
    {
        rootActivity.Dispose();
        meterListener.Dispose();
        activityListener.Dispose();
    }
}
