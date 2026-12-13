namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

/// <summary>One recorded media accessibility measurement.</summary>
/// <param name="Instrument">The instrument name without the <c>catalog.media_accessibility.</c> prefix.</param>
/// <param name="Value">The recorded value.</param>
/// <param name="Tags">The measurement tags.</param>
internal sealed record MediaAccessibilityMeasurement(string Instrument, double Value, IReadOnlyDictionary<string, string?> Tags);
