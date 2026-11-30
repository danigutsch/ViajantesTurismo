namespace ViajantesTurismo.Admin.Domain.Privacy;

/// <summary>Locates and erases the records linked to a data subject.</summary>
public interface ISubjectRecordStore
{
    /// <summary>
    /// Locates the records linked to an Admin customer: every booking that names the customer, the document revisions of
    /// those bookings, and the revisions generated while the customer was a traveler of a booking they have since left.
    /// </summary>
    /// <param name="customerId">The subject's customer identifier.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The inventory.</returns>
    Task<SubjectRecordInventory> Locate(Guid customerId, CancellationToken ct);

    /// <summary>
    /// Deletes the given document revisions that are still unfinalized, inside the caller's transaction, and removes
    /// lineages left empty. A finalized revision is never deleted.
    /// </summary>
    /// <param name="documentIds">The unfinalized revisions to delete.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The number of deleted revisions.</returns>
    Task<int> EraseUnfinalizedDocumentRevisions(IReadOnlyCollection<Guid> documentIds, CancellationToken ct);
}
