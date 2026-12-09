using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using ViajantesTurismo.Catalog.Application;

namespace ViajantesTurismo.Catalog.UnitTests.Media;

/// <summary>Records the media accessibility measurements emitted inside one test's logical operation.</summary>
internal sealed class MediaAccessibilityMetricsRecorder : IDisposable
{
    private const string Prefix = "catalog.media_accessibility.";

    private readonly Activity operation = new Activity(nameof(MediaAccessibilityMetricsRecorder)).Start();

    private readonly MeterListener listener = new();

    private readonly ConcurrentQueue<MediaAccessibilityMeasurement> measurements = new();

    /// <summary>Starts listening to the Catalog media accessibility instruments.</summary>
    public MediaAccessibilityMetricsRecorder()
    {
        listener.InstrumentPublished = static (instrument, owner) =>
        {
            if (instrument.Meter.Name == CatalogTelemetry.Name && instrument.Name.StartsWith(Prefix, StringComparison.Ordinal))
            {
                owner.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) => Record(instrument, value, tags));
        listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) => Record(instrument, value, tags));
        listener.Start();
    }

    /// <summary>Gets the measurements recorded so far, in emission order.</summary>
    public IReadOnlyList<MediaAccessibilityMeasurement> Measurements => [.. measurements];

    /// <inheritdoc />
    public void Dispose()
    {
        listener.Dispose();
        operation.Dispose();
    }

    private void Record(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        if (ReferenceEquals(Activity.Current, operation))
        {
            measurements.Enqueue(new MediaAccessibilityMeasurement(
                instrument.Name[Prefix.Length..],
                value,
                tags.ToArray().ToDictionary(tag => tag.Key, tag => tag.Value?.ToString(), StringComparer.Ordinal)));
        }
    }
}
