using Microsoft.EntityFrameworkCore;
using ViajantesTurismo.Admin.Application.Tours.Settings;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Infrastructure.Tours;

/// <summary>Reads the tour settings from the no-tracking read context.</summary>
/// <param name="dbContext">The Admin read context.</param>
internal sealed class TourSettingsQuery(AdminReadDbContext dbContext) : ITourSettingsQuery
{
    /// <inheritdoc />
    public async Task<GetTourSettingsDto> Read(CancellationToken ct)
    {
        var stored = await dbContext.TourSettings.Select(settings => settings.DefaultCurrency).SingleOrDefaultAsync(ct);
        return new GetTourSettingsDto { DefaultCurrency = (stored ?? TourSettings.InitialDefaultCurrency).Code };
    }
}
