namespace ViajantesTurismo.Admin.Domain.Privacy;

/// <summary>The records Admin holds about one data subject, located through the approved subject linkage.</summary>
public sealed class SubjectRecordInventory
{
    /// <summary>Creates the inventory.</summary>
    /// <param name="customerId">The Admin customer that is the subject.</param>
    /// <param name="documents">
    /// The document revisions of every booking that names the subject as principal or companion, and the revisions that
    /// recorded the subject as a traveler when they were generated.
    /// </param>
    /// <param name="bookings">Every booking that names the subject as principal or companion.</param>
    public SubjectRecordInventory(Guid customerId, IReadOnlyList<SubjectDocumentRecord> documents, IReadOnlyList<SubjectBookingRecord> bookings)
    {
        ArgumentNullException.ThrowIfNull(documents);
        ArgumentNullException.ThrowIfNull(bookings);
        Bookings = bookings;
        CustomerId = customerId;
        Documents = documents;
        DocumentLineageIds = [.. documents.Select(document => document.DocumentLineageId).Distinct()];
    }

    /// <summary>Gets the Admin customer that is the subject.</summary>
    public Guid CustomerId
    {
        get;
    }

    /// <summary>Gets the linked document revisions.</summary>
    public IReadOnlyList<SubjectDocumentRecord> Documents
    {
        get;
    }

    /// <summary>Gets the linked bookings.</summary>
    public IReadOnlyList<SubjectBookingRecord> Bookings
    {
        get;
    }

    /// <summary>Gets each linked document lineage once, for the disposition hold check.</summary>
    public IReadOnlyList<Guid> DocumentLineageIds
    {
        get;
    }
}
