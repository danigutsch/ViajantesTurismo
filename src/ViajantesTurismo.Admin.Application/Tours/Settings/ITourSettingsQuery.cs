using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Tours.Settings;

/// <summary>Reads the company-wide choices for new tours.</summary>
public interface ITourSettingsQuery
{
    /// <summary>Reads the stored settings, or their initial values when none were ever stored.</summary>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The settings.</returns>
    Task<GetTourSettingsDto> Read(CancellationToken ct);
}
