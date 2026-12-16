using Microsoft.EntityFrameworkCore;
using SharedKernel.BuildingBlocks;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore.Npgsql;
using SharedKernel.Results;
using SharedKernel.ContentRights;

namespace ViajantesTurismo.Catalog.Infrastructure.Media;

/// <summary>Stores photo credits and appends their audit records in the same save.</summary>
/// <param name="dbContext">The Catalog context.</param>
internal sealed class EfContentCreditStore(CatalogDbContext dbContext) : IContentCreditStore
{
    /// <summary>The unique rule of the primary key, reported when two requests record the first credit of one image.</summary>
    internal const string ImageRule = "catalog.photo-credit-image";

    private static readonly NpgsqlConstraintViolationParser ViolationParser = new();

    /// <inheritdoc />
    public async ValueTask<ContentCredit?> GetCredit(Guid subjectId, CancellationToken ct) =>
        await dbContext.PhotoCredits.SingleOrDefaultAsync(credit => credit.SubjectId == subjectId, ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async ValueTask<Result> Save(ContentCredit credit, ContentCreditAuditRecord auditRecord, CancellationToken ct)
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
            await dbContext.SaveChangesTranslatingConflicts(ViolationParser, ct).ConfigureAwait(false);
            return Result.Ok();
        }
        catch (UniqueConstraintViolationException exception) when (exception.Rule == ImageRule)
        {
            return ContentCreditErrors.RecordedMeanwhile();
        }
        catch (ConcurrencyConflictException)
        {
            return ContentCreditErrors.ChangedSinceRead();
        }
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<ContentCreditAuditRecord>> ListAudit(Guid subjectId, CancellationToken ct) =>
        await dbContext.PhotoCreditAuditRecords.AsNoTracking()
            .Where(record => record.SubjectId == subjectId)
            .OrderBy(record => record.OccurredAt)
            .ThenBy(record => record.Id)
            .ToArrayAsync(ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async ValueTask<IReadOnlyDictionary<Guid, ContentCredit>> ListPublished(IReadOnlyCollection<Guid> subjectIds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(subjectIds);

        return await dbContext.PhotoCredits.AsNoTracking()
            .Where(credit => subjectIds.Contains(credit.SubjectId) && credit.Status == ContentCreditStatus.Published)
            .ToDictionaryAsync(credit => credit.SubjectId, ct).ConfigureAwait(false);
    }
}
