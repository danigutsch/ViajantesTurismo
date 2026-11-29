using Microsoft.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Infrastructure.Payments;

namespace ViajantesTurismo.Admin.Infrastructure.Privacy;

/// <summary>
/// Locates a subject's bookings through the bookings that name the customer, and its documents through those bookings
/// and through the travelers each revision recorded when it was generated. It also erases unfinalized document revisions.
/// </summary>
/// <param name="dbContext">The write context whose transaction the erasure joins.</param>
/// <param name="timeProvider">Dates the disposition history entry of each erased revision.</param>
internal sealed class SubjectRecordStore(AdminWriteDbContext dbContext, TimeProvider timeProvider) : ISubjectRecordStore
{
    /// <inheritdoc />
    public async Task<SubjectRecordInventory> Locate(Guid customerId, CancellationToken ct)
    {
        var linkedBookings = dbContext.Tours.SelectMany(tour => tour.Bookings)
            .Where(booking => booking.PrincipalCustomer.CustomerId == customerId
                || (booking.CompanionCustomer != null && booking.CompanionCustomer.CustomerId == customerId));
        var bookingIds = linkedBookings.Select(booking => booking.Id);
        var financialBookingIds = dbContext.Set<PaymentHistoryRow>().Select(row => row.BookingId);
        var bookings = await linkedBookings
            .OrderBy(booking => booking.BookingDate)
            .ThenBy(booking => booking.Id)
            .Select(booking => new SubjectBookingRecord(
                booking.Id,
                booking.Status,
                booking.PrincipalCustomer.CustomerId == customerId,
                booking.Notes != null || booking.Discount.Reason != null,
                financialBookingIds.Contains(booking.Id)))
            .ToListAsync(ct);
        var documents = await dbContext.DocumentDrafts.AsNoTracking()
            .Where(document => document.BookingId != null
                && (bookingIds.Contains(document.BookingId.Value) || document.TravelerCustomerIds.Contains(customerId)))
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
        return new SubjectRecordInventory(customerId, documents, bookings);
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
        var candidates = await dbContext.DocumentDrafts
            .Where(document => ids.Contains(document.Id) && document.FinalizedAt == null)
            .Select(document => new { document.Id, document.DocumentLineageId })
            .ToArrayAsync(ct);
        var lineageIds = await dbContext.DocumentDrafts
            .Where(document => ids.Contains(document.Id))
            .Select(document => document.DocumentLineageId)
            .Distinct()
            .ToArrayAsync(ct);
        var candidateIds = candidates.Select(candidate => candidate.Id).ToArray();
        var removed = await dbContext.DocumentDrafts
            .Where(document => candidateIds.Contains(document.Id) && document.FinalizedAt == null)
            .ExecuteDeleteAsync(ct);
        if (removed > 0)
        {
            var remaining = removed == candidateIds.Length
                ? []
                : await dbContext.DocumentDrafts.Where(document => candidateIds.Contains(document.Id)).Select(document => document.Id).ToArrayAsync(ct);
            DocumentDispositionHistoryLog.RecordRemovals(
                dbContext,
                candidates.Where(candidate => !remaining.Contains(candidate.Id)).Select(candidate => (candidate.Id, (Guid?)candidate.DocumentLineageId)),
                DocumentDispositionHistoryLog.DraftErased,
                timeProvider.GetUtcNow().UtcDateTime);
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
