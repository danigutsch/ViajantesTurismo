namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Observability;

/// <summary>What one live-database metric run observed: the exported points and what the probe command returned.</summary>
/// <param name="Points">The exported measurements with their tags.</param>
/// <param name="ProbeResult">The value the probe query returned, or <see langword="null"/> when the cache probe ran instead.</param>
/// <param name="CachedValue">The value the cache probe read, or <see langword="null"/> when nothing was cached or the query probe ran.</param>
/// <param name="Flushed">Whether the meter provider flushed its readers.</param>
internal sealed record PostgreSqlMetricRun(
    IReadOnlyList<(string Instrument, IReadOnlyList<KeyValuePair<string, object?>> Tags)> Points,
    string? ProbeResult,
    byte[]? CachedValue,
    bool Flushed);
