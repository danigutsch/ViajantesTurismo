using ViajantesTurismo.Admin.Application.Tours;

namespace ViajantesTurismo.Admin.Infrastructure.Tours;

/// <summary>Only applies a Catalog completion to its matching pending retirement.</summary>
internal sealed class TourRetirementCompletion(AdminWriteDbContext dbContext) : ITourRetirementCompletion
{
    /// <inheritdoc />
    public async Task RecordApplied(Guid tourId, Guid retirementId, DateTimeOffset appliedAt, CancellationToken ct)
    {
        var tour = await dbContext.Tours.FindAsync([tourId], ct);
        tour?.RecordCatalogRetirement(retirementId, appliedAt);
        _ = await dbContext.SaveChangesAsync(ct);
    }
}
