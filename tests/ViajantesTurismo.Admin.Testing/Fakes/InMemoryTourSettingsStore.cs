using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Testing.Fakes;

/// <summary>Keeps the tour settings in memory; added settings are visible immediately, as after a save.</summary>
public sealed class InMemoryTourSettingsStore : ITourSettingsStore
{
    /// <summary>Gets the stored settings, or <see langword="null" /> when none were stored.</summary>
    public TourSettings? Stored
    {
        get; private set;
    }

    /// <inheritdoc />
    public Task<TourSettings?> GetSettings(CancellationToken ct) => Task.FromResult(Stored);

    /// <inheritdoc />
    public void Add(TourSettings settings) => Stored = settings;
}
