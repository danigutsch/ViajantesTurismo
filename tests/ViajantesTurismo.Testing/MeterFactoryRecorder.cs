using System.Diagnostics.Metrics;

namespace ViajantesTurismo.Testing;

/// <summary>Records measurements from one host's meter factory.</summary>
public sealed class MeterFactoryRecorder : IDisposable
{
    private readonly MeterListener listener = new();
    private readonly List<(string Instrument, long Value, KeyValuePair<string, object?>[] Tags)> measurements = [];
    private readonly List<(string Instrument, double Value, KeyValuePair<string, object?>[] Tags)> durations = [];

    /// <summary>Starts listening to instruments whose meter is scoped by the given meter factory.</summary>
    public MeterFactoryRecorder(IMeterFactory meterFactory)
    {
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (ReferenceEquals(instrument.Meter.Scope, meterFactory))
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
        {
            lock (measurements)
            {
                measurements.Add((instrument.Name, value, tags.ToArray()));
            }
        });
        listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) =>
        {
            lock (durations)
            {
                durations.Add((instrument.Name, value, tags.ToArray()));
            }
        });
        listener.Start();
    }

    /// <summary>Records the current values of observable instruments.</summary>
    public void Observe() => listener.RecordObservableInstruments();

    /// <summary>Returns counter measurements for the named instrument.</summary>
    public (long Value, KeyValuePair<string, object?>[] Tags)[] Counters(string instrument)
    {
        lock (measurements)
        {
            return [.. measurements.Where(m => m.Instrument == instrument).Select(m => (m.Value, m.Tags))];
        }
    }

    /// <summary>Returns histogram measurements for the named instrument.</summary>
    public (double Value, KeyValuePair<string, object?>[] Tags)[] Histograms(string instrument)
    {
        lock (durations)
        {
            return [.. durations.Where(m => m.Instrument == instrument).Select(m => (m.Value, m.Tags))];
        }
    }

    /// <summary>Sums the recorded values of the instrument whose tag matches the given name and value.</summary>
    public long Sum(string instrument, string tagName, string tagValue)
    {
        lock (measurements)
        {
            return measurements
                .Where(m => m.Instrument == instrument && m.Tags.Any(t => t.Key == tagName && Equals(t.Value, tagValue)))
                .Sum(m => m.Value);
        }
    }

    /// <summary>Returns the most recent integer value recorded for the instrument.</summary>
    public long Last(string instrument)
    {
        lock (measurements)
        {
            return measurements.Last(m => m.Instrument == instrument).Value;
        }
    }

    /// <summary>Returns the distinct, sorted tag names of the integer measurements of the instrument.</summary>
    public string[] TagNames(string instrument)
    {
        lock (measurements)
        {
            return [.. measurements
                .Where(m => m.Instrument == instrument)
                .SelectMany(m => m.Tags.Select(t => t.Key))
                .Distinct()
                .Order()];
        }
    }

    /// <summary>Stops listening to instruments.</summary>
    public void Dispose() => listener.Dispose();
}
