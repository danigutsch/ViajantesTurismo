using Microsoft.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Infrastructure.Privacy;

/// <summary>Locates a subject's records through the bookings that name the customer and erases unfinalized document revisions.</summary>
/// <param name="dbContext">The write context whose transaction the erasure joins.</param>
internal sealed class SubjectRecordStore(AdminWriteDbContext dbContext) : ISubjectRecordStore
{
    /// <inheritdoc />
    public async Task<SubjectRecordInventory> Locate(Guid customerId, CancellationToken ct)
    {
        var bookingIds = dbContext.Tours.SelectMany(tour => tour.Bookings)
            .Where(booking => booking.PrincipalCustomer.CustomerId == customerId
                || (booking.CompanionCustomer != null && booking.CompanionCustomer.CustomerId == customerId))
            .Select(booking => booking.Id);
        var documents = await dbContext.DocumentDrafts.AsNoTracking()
            .Where(document => document.BookingId != null && bookingIds.Contains(document.BookingId.Value))
            .OrderBy(document => document.CreatedAt)
            .ThenBy(document => document.Id)
            .Select(document => new SubjectDocumentRecord(
                document.Id,
                document.DocumentLineageId,
                document.BookingId!.Value,
                document.Type,
                document.Status,
                document.Revision,
                document.CreatedAt,
                document.FinalizedAt))
            .ToListAsync(ct);
        return new SubjectRecordInventory(customerId, documents);
    }

    /// <inheritdoc />
    public async Task<int> EraseUnfinalizedDocumentRevisions(IReadOnlyCollection<Guid> documentIds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(documentIds);
        if (documentIds.Count == 0)
        {
            return 0;
        }

        var ids = documentIds.ToArray();
        var lineageIds = await dbContext.DocumentDrafts
            .Where(document => ids.Contains(document.Id))
            .Select(document => document.DocumentLineageId)
            .Distinct()
            .ToArrayAsync(ct);
        var removed = await dbContext.DocumentDrafts
            .Where(document => ids.Contains(document.Id) && document.FinalizedAt == null)
            .ExecuteDeleteAsync(ct);
        if (removed > 0)
        {
            _ = await dbContext.DocumentLineages
                .Where(lineage => lineageIds.Contains(lineage.Id) && lineage.Revisions.Any())
                .ExecuteUpdateAsync(setters => setters.SetProperty(lineage => lineage.Version, lineage => lineage.Version + 1), ct);
            _ = await dbContext.DocumentLineages
                .Where(lineage => lineageIds.Contains(lineage.Id) && !lineage.Revisions.Any())
                .ExecuteDeleteAsync(ct);
        }

        return removed;
    }
}
