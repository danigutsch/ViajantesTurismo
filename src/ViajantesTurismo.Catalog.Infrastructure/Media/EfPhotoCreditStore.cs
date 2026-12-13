using Microsoft.EntityFrameworkCore;
using SharedKernel.BuildingBlocks;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore.Npgsql;
using SharedKernel.Results;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Infrastructure.Media;

/// <summary>Stores photo credits and appends their audit records in the same save.</summary>
/// <param name="dbContext">The Catalog context.</param>
internal sealed class EfPhotoCreditStore(CatalogDbContext dbContext) : IPhotoCreditStore
{
    /// <summary>The unique rule of the primary key, reported when two requests record the first credit of one image.</summary>
    internal const string ImageRule = "catalog.photo-credit-image";

    private static readonly NpgsqlUniqueViolationParser UniqueViolationParser = new();

    /// <inheritdoc />
    public async ValueTask<PhotoCredit?> GetCredit(Guid imageId, CancellationToken ct) =>
        await dbContext.PhotoCredits.SingleOrDefaultAsync(credit => credit.ImageId == imageId, ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async ValueTask<Result> Save(PhotoCredit credit, PhotoCreditAuditRecord auditRecord, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(credit);
        ArgumentNullException.ThrowIfNull(auditRecord);

        if (dbContext.Entry(credit).State == EntityState.Detached)
        {
            dbContext.PhotoCredits.Add(credit);
        }

        dbContext.PhotoCreditAuditRecords.Add(auditRecord);
        try
        {
            await dbContext.SaveChangesTranslatingConflicts(UniqueViolationParser, ct).ConfigureAwait(false);
            return Result.Ok();
        }
        catch (UniqueConstraintViolationException exception) when (exception.Rule == ImageRule)
        {
            return PhotoCreditErrors.RecordedMeanwhile();
        }
        catch (ConcurrencyConflictException)
        {
            return PhotoCreditErrors.ChangedSinceRead();
        }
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
