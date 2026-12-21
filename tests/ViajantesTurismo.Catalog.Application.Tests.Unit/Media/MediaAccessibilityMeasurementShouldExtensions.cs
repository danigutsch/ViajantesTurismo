namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

/// <summary>Assertions on the measurements a <see cref="MediaAccessibilityMetricsRecorder"/> captured.</summary>
internal static class MediaAccessibilityMeasurementShouldExtensions
{
    private const string OutcomeTag = "catalog.outcome";

    /// <summary>Asserts that exactly one measurement was recorded: the instrument counted once with the outcome tag.</summary>
    /// <returns>The recorded measurement, for checks of its other tags.</returns>
    internal static MediaAccessibilityMeasurement ShouldHaveCountedOnce(
        this IReadOnlyList<MediaAccessibilityMeasurement> measurements, string instrument, string outcome)
    {
        var counted = measurements.ShouldHaveSingleItem();
        counted.Instrument.ShouldBe(instrument);
        counted.Value.ShouldBe(1);
        counted.Tags[OutcomeTag].ShouldBe(outcome);
        return counted;
    }
}
