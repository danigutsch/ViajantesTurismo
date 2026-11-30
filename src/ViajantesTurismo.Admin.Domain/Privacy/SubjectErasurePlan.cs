namespace ViajantesTurismo.Admin.Domain.Privacy;

/// <summary>
/// Decides what an approved erasure may change. A disposition hold on any of the subject's document lineages refuses the
/// whole erasure, and so does a pending or confirmed booking that still needs the customer's data. Otherwise unfinalized
/// document revisions are erased, booking notes are cleared and the customer profile is anonymized, while finalized
/// revisions and payment and financial records are kept, restricted, as retention exceptions.
/// </summary>
public sealed class SubjectErasurePlan
{
    private SubjectErasurePlan(
        SubjectRequestRefusalReason? refusal,
        IReadOnlyList<Guid> draftRevisionIds,
        int retainedFinalizedRevisions,
        IReadOnlyList<Guid> bookingIdsWithNotes,
        IReadOnlyList<Guid> coveredBookingIds,
        int restrictedFinancialRecords)
    {
        Refusal = refusal;
        DraftRevisionIds = draftRevisionIds;
        RetainedFinalizedRevisions = retainedFinalizedRevisions;
        BookingIdsWithNotes = bookingIdsWithNotes;
        CoveredBookingIds = coveredBookingIds;
        RestrictedFinancialRecords = restrictedFinancialRecords;
    }

    /// <summary>Gets the retention exception that refuses the erasure, or <see langword="null" /> when it may proceed.</summary>
    public SubjectRequestRefusalReason? Refusal
    {
        get;
    }

    /// <summary>Gets the unfinalized document revisions to erase.</summary>
    public IReadOnlyList<Guid> DraftRevisionIds
    {
        get;
    }

    /// <summary>Gets the number of finalized revisions kept as a retention exception.</summary>
    public int RetainedFinalizedRevisions
    {
        get;
    }

    /// <summary>Gets the bookings whose notes the erasure clears.</summary>
    public IReadOnlyList<Guid> BookingIdsWithNotes
    {
        get;
    }

    /// <summary>
    /// Gets every booking that names the subject. The erasure leaves none of them with staff text, so the disposition history
    /// records each one and a restore replay clears text that a restored backup brings back.
    /// </summary>
    public IReadOnlyList<Guid> CoveredBookingIds
    {
        get;
    }

    /// <summary>Gets the number of bookings whose payment and financial records are kept, restricted.</summary>
    public int RestrictedFinancialRecords
    {
        get;
    }

    /// <summary>Gets whether the erasure anonymizes the customer profile.</summary>
    public bool AnonymizesCustomer => Refusal is null;

    /// <summary>Plans the erasure of the inventory given the lineages a disposition hold restrains.</summary>
    /// <param name="inventory">The subject's records.</param>
    /// <param name="heldLineageIds">The subject's lineages a hold restrains at decision time.</param>
    /// <returns>The plan.</returns>
    public static SubjectErasurePlan For(SubjectRecordInventory inventory, IReadOnlySet<Guid> heldLineageIds)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(heldLineageIds);

        if (inventory.DocumentLineageIds.Any(heldLineageIds.Contains))
        {
            return Refuse(SubjectRequestRefusalReason.DispositionHold);
        }

        if (inventory.Bookings.Any(booking => booking.IsActive))
        {
            return Refuse(SubjectRequestRefusalReason.ActiveBooking);
        }

        return new SubjectErasurePlan(
            null,
            [.. inventory.Documents.Where(document => !document.IsFinalized).Select(document => document.DocumentId)],
            inventory.Documents.Count(document => document.IsFinalized),
            [.. inventory.Bookings.Where(booking => booking.HasNotes).Select(booking => booking.BookingId)],
            [.. inventory.Bookings.Select(booking => booking.BookingId)],
            inventory.Bookings.Count(booking => booking.HasFinancialRecords));
    }

    /// <summary>Returns the outcome once the plan was carried out.</summary>
    /// <param name="erasedDraftRevisions">The number of unfinalized revisions actually erased.</param>
    /// <param name="erasedBookingNotes">The number of bookings whose notes were actually cleared.</param>
    /// <param name="customerAnonymized">Whether the customer profile was actually anonymized.</param>
    /// <returns>The refusal, or the counts of the carried-out erasure.</returns>
    public SubjectErasureOutcome Complete(int erasedDraftRevisions, int erasedBookingNotes = 0, bool customerAnonymized = false) =>
        Refusal is { } refusal
            ? SubjectErasureOutcome.Refused(refusal)
            : SubjectErasureOutcome.Erased(
                erasedDraftRevisions, RetainedFinalizedRevisions, customerAnonymized, erasedBookingNotes, RestrictedFinancialRecords);

    private static SubjectErasurePlan Refuse(SubjectRequestRefusalReason reason) => new(reason, [], 0, [], [], 0);
}
