using Microsoft.EntityFrameworkCore;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Infrastructure.Media;

/// <summary>Stores photo credits and appends their audit records in the same save.</summary>
/// <param name="dbContext">The Catalog context.</param>
internal sealed class EfPhotoCreditStore(CatalogDbContext dbContext) : IPhotoCreditStore
{
    /// <inheritdoc />
    public async ValueTask<PhotoCredit?> GetCredit(Guid imageId, CancellationToken ct) =>
        await dbContext.PhotoCredits.SingleOrDefaultAsync(credit => credit.ImageId == imageId, ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async ValueTask Save(PhotoCredit credit, PhotoCreditAuditRecord auditRecord, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(credit);
        ArgumentNullException.ThrowIfNull(auditRecord);

        if (dbContext.Entry(credit).State == EntityState.Detached)
        {
            dbContext.PhotoCredits.Add(credit);
        }

        dbContext.PhotoCreditAuditRecords.Add(auditRecord);
        await dbContext.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<PhotoCreditAuditRecord>> ListAudit(Guid imageId, CancellationToken ct) =>
        await dbContext.PhotoCreditAuditRecords.AsNoTracking()
            .Where(record => record.ImageId == imageId)
            .OrderBy(record => record.OccurredAt)
            .ThenBy(record => record.Id)
            .ToArrayAsync(ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async ValueTask<IReadOnlyDictionary<Guid, PhotoCredit>> ListPublished(IReadOnlyCollection<Guid> imageIds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(imageIds);

        return await dbContext.PhotoCredits.AsNoTracking()
            .Where(credit => imageIds.Contains(credit.ImageId) && credit.Status == PhotoCreditStatus.Published)
            .ToDictionaryAsync(credit => credit.ImageId, ct).ConfigureAwait(false);
    }
}
