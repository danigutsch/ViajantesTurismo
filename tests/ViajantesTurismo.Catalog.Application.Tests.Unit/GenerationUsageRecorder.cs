using System.Collections.Concurrent;
using System.Diagnostics.Metrics;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

/// <summary>Records the token and cost measurements that accessibility draft generation reports.</summary>
internal sealed class GenerationUsageRecorder : IDisposable
{
    private readonly ConcurrentQueue<(long Value, KeyValuePair<string, object?>[] Tags)> tokens = new();
    private readonly ConcurrentQueue<(double Value, KeyValuePair<string, object?>[] Tags)> costs = new();
    private readonly MeterListener listener;

    /// <summary>Starts listening to the token and cost instruments of the Catalog meter.</summary>
    public GenerationUsageRecorder()
    {
        listener = new MeterListener
        {
            InstrumentPublished = static (instrument, owner) =>
            {
                if (instrument.Meter.Name == CatalogTelemetry.Name
                    && instrument.Name is "catalog.media_accessibility.generation.tokens" or "catalog.media_accessibility.generation.cost_usd")
                {
                    owner.EnableMeasurementEvents(instrument);
                }
            }
        };
        listener.SetMeasurementEventCallback<long>((_, value, tags, _) => tokens.Enqueue((value, tags.ToArray())));
        listener.SetMeasurementEventCallback<double>((_, value, tags, _) => costs.Enqueue((value, tags.ToArray())));
        listener.Start();
    }

    /// <summary>Requires one token measurement per non-negative count, tagged only with its token type, and one untagged cost measurement when the cost is not negative.</summary>
    /// <param name="inputTokens">The input token count the provider reported, if any.</param>
    /// <param name="outputTokens">The output token count the provider reported, if any.</param>
    /// <param name="cost">The cost in US dollars the provider reported, if any.</param>
    public void ShouldHaveCounted(long? inputTokens, long? outputTokens, decimal? cost)
    {
        var expectedTokens = new List<(long Value, object Kind)>();
        if (inputTokens is { } input && input >= 0)
        {
            expectedTokens.Add((input, "input"));
        }
        if (outputTokens is { } output && output >= 0)
        {
            expectedTokens.Add((output, "output"));
        }
        var actualTokens = tokens.Select(static measurement =>
        {
            var tag = measurement.Tags.ShouldHaveSingleItem();
            tag.Key.ShouldBe("gen_ai.token.type");
            return (measurement.Value, tag.Value.ShouldNotBeNull());
        });
        actualTokens.ShouldBe(expectedTokens);
        if (cost is { } usd && usd >= 0)
        {
            var (value, tags) = costs.ShouldHaveSingleItem();
            value.ShouldBe((double)usd);
            tags.ShouldBeEmpty();
        }
        else
        {
            costs.ShouldBeEmpty();
        }
    }

    /// <inheritdoc />
    public void Dispose() => listener.Dispose();
}
