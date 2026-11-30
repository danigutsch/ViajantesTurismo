using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Privacy;

/// <summary>
/// Carries out an approved erasure inside the caller's transaction: it checks the approver under the staffing rule,
/// locates the subject's records, checks every linked lineage for a disposition hold once, and changes only what the plan
/// allows. It deletes unfinalized document drafts, clears booking notes and discount reasons and anonymizes the customer profile; finalized
/// documents and payment and financial records are kept. A held lineage or an active booking refuses the erasure; an
/// unknown hold state faults instead of erasing. The anonymization and every covered booking are recorded in the
/// disposition history in the same transaction, so a restore replay can erase them again.
/// </summary>
/// <param name="records">The subject record store.</param>
/// <param name="holdGate">The disposition hold check.</param>
/// <param name="customers">The customer store.</param>
/// <param name="tours">The tour store that owns the bookings.</param>
/// <param name="history">The disposition history that records the erasure with identifiers only.</param>
/// <param name="clock">The clock that stamps the anonymization.</param>
public sealed class SubjectErasureExecutor(
    ISubjectRecordStore records,
    DocumentHoldGate holdGate,
    ICustomerStore customers,
    ITourStore tours,
    IDocumentDispositionHistoryStore history,
    TimeProvider clock)
{
    /// <summary>Approves and carries out the pending erasure of a case.</summary>
    /// <param name="subjectCase">The case awaiting approval.</param>
    /// <param name="approverId">The authenticated approver.</param>
    /// <param name="at">The UTC decision instant.</param>
    /// <param name="staffing">The active staff at decision time.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>Success, or the typed reason the approval was refused before anything changed.</returns>
    /// <exception cref="SharedKernel.DispositionHold.DispositionHoldStateUnknownException">Thrown when hold state cannot be determined.</exception>
    public async Task<Result> Approve(SubjectRequestCase subjectCase, string approverId, DateTimeOffset at, ActiveStaff staffing, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(subjectCase);

        var allowed = subjectCase.EnsureCanApproveErasure(approverId, staffing);
        if (allowed.IsFailure)
        {
            return allowed;
        }

        var inventory = await records.Locate(subjectCase.SubjectCustomerId, ct);
        var held = await holdGate.FindHeldLineages(inventory.DocumentLineageIds, ct);
        var plan = SubjectErasurePlan.For(inventory, held);
        if (plan.Refusal is not null)
        {
            return subjectCase.ApproveErasure(approverId, at, staffing, plan.Complete(0));
        }

        var erasedDrafts = plan.DraftRevisionIds.Count > 0 ? await records.EraseUnfinalizedDocumentRevisions(plan.DraftRevisionIds, ct) : 0;
        var erasedNotes = await EraseBookingNotes(plan.BookingIdsWithNotes, ct);
        var erasedAt = clock.GetUtcNow();
        var anonymized = await AnonymizeCustomer(subjectCase.SubjectCustomerId, erasedAt, ct);
        foreach (var bookingId in plan.CoveredBookingIds)
        {
            Record(DocumentDispositionEntry.BookingStaffTextErased(bookingId, erasedAt));
        }

        return subjectCase.ApproveErasure(approverId, at, staffing, plan.Complete(erasedDrafts, erasedNotes, anonymized));
    }

    private async Task<int> EraseBookingNotes(IReadOnlyList<Guid> bookingIds, CancellationToken ct)
    {
        var erased = 0;
        foreach (var bookingId in bookingIds)
        {
            var tour = await tours.GetByBookingId(bookingId, ct);
            if (tour is not null && tour.EraseBookingStaffText(bookingId).IsSuccess)
            {
                erased++;
            }
        }

        return erased;
    }

    private async Task<bool> AnonymizeCustomer(Guid customerId, DateTimeOffset at, CancellationToken ct)
    {
        var customer = await customers.GetById(customerId, ct);
        if (customer is null || customer.Anonymize(at).IsFailure)
        {
            return false;
        }

        Record(DocumentDispositionEntry.CustomerAnonymized(customerId, at));
        return true;
    }

    private void Record(Result<DocumentDispositionEntry> entry) =>
        history.Add(entry.IsSuccess ? entry.Value : throw new InvalidOperationException("An erasure could not form its disposition history entry."));
}
