using SharedKernel.Domain;

namespace ViajantesTurismo.Admin.Domain.Privacy;

/// <summary>The result of carrying out an approved erasure: refused under a retention exception, or the records it changed.</summary>
public sealed class SubjectErasureOutcome : ValueObject
{
    private SubjectErasureOutcome(
        SubjectRequestRefusalReason? refusal,
        int erasedDraftRevisions,
        int retainedFinalizedRevisions,
        bool customerAnonymized,
        int erasedBookingNotes,
        int restrictedFinancialRecords)
    {
        Refusal = refusal;
        ErasedDraftRevisions = erasedDraftRevisions;
        RetainedFinalizedRevisions = retainedFinalizedRevisions;
        CustomerAnonymized = customerAnonymized;
        ErasedBookingNotes = erasedBookingNotes;
        RestrictedFinancialRecords = restrictedFinancialRecords;
    }

    /// <summary>Gets the retention exception that refused the erasure, or <see langword="null" /> when it was carried out.</summary>
    public SubjectRequestRefusalReason? Refusal
    {
        get;
    }

    /// <summary>Gets the number of unfinalized document revisions the erasure deleted.</summary>
    public int ErasedDraftRevisions
    {
        get;
    }

    /// <summary>Gets the number of finalized, superseded or voided revisions kept as a retention exception.</summary>
    public int RetainedFinalizedRevisions
    {
        get;
    }

    /// <summary>Gets whether the customer profile was irreversibly anonymized.</summary>
    public bool CustomerAnonymized
    {
        get;
    }

    /// <summary>Gets the number of bookings whose notes the erasure cleared.</summary>
    public int ErasedBookingNotes
    {
        get;
    }

    /// <summary>Gets the number of bookings whose payment and financial records were kept, restricted, as a retention exception.</summary>
    public int RestrictedFinancialRecords
    {
        get;
    }

    /// <summary>Gets whether a retention exception refused the erasure.</summary>
    public bool IsRefused => Refusal is not null;

    /// <summary>Gets the number of records the erasure removed, cleared or anonymized.</summary>
    public int ErasedRecords => ErasedDraftRevisions + ErasedBookingNotes + (CustomerAnonymized ? 1 : 0);

    /// <summary>Gets the number of records the erasure kept under a retention exception.</summary>
    public int RetainedRecords => RetainedFinalizedRevisions + RestrictedFinancialRecords;

    /// <summary>Creates the outcome of an erasure a retention exception refused; nothing was changed.</summary>
    /// <param name="reason">The retention exception.</param>
    /// <returns>The outcome.</returns>
    public static SubjectErasureOutcome Refused(SubjectRequestRefusalReason reason) => new(reason, 0, 0, false, 0, 0);

    /// <summary>Creates the outcome of a carried-out erasure.</summary>
    /// <param name="erasedDraftRevisions">The deleted unfinalized revisions.</param>
    /// <param name="retainedFinalizedRevisions">The finalized revisions kept as a retention exception.</param>
    /// <param name="customerAnonymized">Whether the customer profile was anonymized.</param>
    /// <param name="erasedBookingNotes">The bookings whose notes were cleared.</param>
    /// <param name="restrictedFinancialRecords">The bookings whose financial records were kept, restricted.</param>
    /// <returns>The outcome.</returns>
    public static SubjectErasureOutcome Erased(
        int erasedDraftRevisions,
        int retainedFinalizedRevisions,
        bool customerAnonymized = false,
        int erasedBookingNotes = 0,
        int restrictedFinancialRecords = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(erasedDraftRevisions);
        ArgumentOutOfRangeException.ThrowIfNegative(retainedFinalizedRevisions);
        ArgumentOutOfRangeException.ThrowIfNegative(erasedBookingNotes);
        ArgumentOutOfRangeException.ThrowIfNegative(restrictedFinancialRecords);
        return new SubjectErasureOutcome(
            null, erasedDraftRevisions, retainedFinalizedRevisions, customerAnonymized, erasedBookingNotes, restrictedFinancialRecords);
    }

    /// <inheritdoc />
    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Refusal;
        yield return ErasedDraftRevisions;
        yield return RetainedFinalizedRevisions;
        yield return CustomerAnonymized;
        yield return ErasedBookingNotes;
        yield return RestrictedFinancialRecords;
    }
}
