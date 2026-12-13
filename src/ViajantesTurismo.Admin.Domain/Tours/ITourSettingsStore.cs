namespace ViajantesTurismo.Admin.Domain.Tours;

/// <summary>Stores the company-wide choices for new tours.</summary>
public interface ITourSettingsStore
{
    /// <summary>Loads the settings for a change.</summary>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The settings, or <see langword="null" /> when none were ever stored.</returns>
    Task<TourSettings?> GetSettings(CancellationToken ct);

    /// <summary>Stages the first settings.</summary>
    /// <param name="settings">The settings to add.</param>
    void Add(TourSettings settings);
}
