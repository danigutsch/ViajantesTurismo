using Microsoft.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Infrastructure.Tours;

/// <summary>EF Core tour settings over the Admin write context.</summary>
/// <param name="dbContext">The write context that tracks and commits the settings.</param>
internal sealed class TourSettingsStore(AdminWriteDbContext dbContext) : ITourSettingsStore
{
    /// <inheritdoc />
    public async Task<TourSettings?> GetSettings(CancellationToken ct) => await dbContext.TourSettings.SingleOrDefaultAsync(ct);

    /// <inheritdoc />
    public void Add(TourSettings settings) => dbContext.TourSettings.Add(settings);
}
