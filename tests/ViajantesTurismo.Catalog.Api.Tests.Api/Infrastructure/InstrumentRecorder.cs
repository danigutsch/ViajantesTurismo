using System.Collections.Concurrent;
using System.Diagnostics.Metrics;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>Records what one named instrument measures: the <c>catalog.outcome</c> tags of counts and the values of histograms.</summary>
internal sealed class InstrumentRecorder : IDisposable
{
    private readonly MeterListener listener;
    private readonly ConcurrentQueue<string> outcomes = new();
    private readonly ConcurrentQueue<double> values = new();

    /// <summary>Starts listening to the instrument with the name.</summary>
    public InstrumentRecorder(string instrumentName)
    {
        ArgumentException.ThrowIfNullOrEmpty(instrumentName);
        listener = new MeterListener
        {
            InstrumentPublished = (instrument, meterListener) =>
            {
                if (instrument.Name == instrumentName)
                {
                    meterListener.EnableMeasurementEvents(instrument);
                }
            }
        };
        listener.SetMeasurementEventCallback<long>((_, _, tags, _) =>
        {
            foreach (var tag in tags)
            {
                if (tag.Key == "catalog.outcome" && tag.Value is string outcome)
                {
                    outcomes.Enqueue(outcome);
                }
            }
        });
        listener.SetMeasurementEventCallback<double>((_, value, _, _) => values.Enqueue(value));
        listener.Start();
    }

    /// <summary>The <c>catalog.outcome</c> tag values of the counts, in order.</summary>
    public IReadOnlyCollection<string> Outcomes => outcomes;

    /// <summary>The values of the histogram, in order.</summary>
    public IReadOnlyCollection<double> Values => values;

    /// <inheritdoc />
    public void Dispose() => listener.Dispose();
}
