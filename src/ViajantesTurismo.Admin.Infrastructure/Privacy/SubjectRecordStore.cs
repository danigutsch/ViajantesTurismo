using Microsoft.EntityFrameworkCore;
using SharedKernel.DocumentWorkflow.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Infrastructure.Documents;
using ViajantesTurismo.Admin.Infrastructure.Payments;

namespace ViajantesTurismo.Admin.Infrastructure.Privacy;

/// <summary>
/// Locates a subject's bookings through the bookings that name the customer, and its documents through those bookings
/// and through the travelers each revision recorded when it was generated. It also erases unfinalized document revisions.
/// </summary>
/// <param name="dbContext">The write context whose transaction the erasure joins.</param>
/// <param name="lineages">Reads the document revisions.</param>
/// <param name="documents">Discards the unfinalized revisions.</param>
/// <param name="timeProvider">Dates the disposition history entry of each erased revision.</param>
internal sealed class SubjectRecordStore(
    AdminWriteDbContext dbContext,
    DocumentWorkflowReader<AdminWriteDbContext> lineages,
    DocumentStore documents,
    TimeProvider timeProvider) : ISubjectRecordStore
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
        var documentRecords = await (
            from revision in lineages.Revisions
            join document in dbContext.TravelDocuments on revision.LineageId equals document.Id
            join facts in dbContext.TravelDocumentRevisions on revision.Id equals facts.Id
            where document.BookingId != null
                && (bookingIds.Contains(document.BookingId.Value) || facts.TravelerCustomerIds.Contains(customerId))
            orderby revision.CreatedAt, revision.Id
            select new SubjectDocumentRecord(
                revision.Id,
                document.Id,
                document.BookingId!.Value,
                document.Type,
                revision.Status,
                revision.Number,
                revision.CreatedAt,
                revision.FinalizedAt))
            .ToListAsync(ct);
        return new SubjectRecordInventory(customerId, documentRecords, bookings);
    }

    /// <inheritdoc />
    public async Task<int> EraseUnfinalizedDocumentRevisions(IReadOnlyCollection<Guid> documentIds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(documentIds);
        return documentIds.Count == 0
            ? 0
            : await documents.DiscardDrafts(documentIds, DraftDiscardReasons.Erasure, timeProvider.GetUtcNow(), ct);
    }
}
