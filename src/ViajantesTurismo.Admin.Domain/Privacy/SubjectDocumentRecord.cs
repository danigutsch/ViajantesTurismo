using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Domain.Privacy;

/// <summary>
/// One generated document revision linked to a data subject through a booking that names the subject now or named the
/// subject when the revision was generated. It carries metadata only, never field values.
/// </summary>
/// <param name="DocumentId">The revision identifier.</param>
/// <param name="DocumentLineageId">The lineage a disposition hold can restrain.</param>
/// <param name="BookingId">The source booking of the revision. The subject may have left it since.</param>
/// <param name="Type">The document type.</param>
/// <param name="Status">The revision status.</param>
/// <param name="Revision">The revision number within the lineage.</param>
/// <param name="CreatedAt">When the revision was generated.</param>
/// <param name="FinalizedAt">When the revision was finalized, or <see langword="null" /> when it never was.</param>
public sealed record SubjectDocumentRecord(
    Guid DocumentId,
    Guid DocumentLineageId,
    Guid BookingId,
    DocumentType Type,
    DocumentLifecycleStatus Status,
    int Revision,
    DateTimeOffset CreatedAt,
    DateTimeOffset? FinalizedAt)
{
    /// <summary>Gets whether the revision was ever finalized, so it is a retained finalized, superseded or voided artifact.</summary>
    public bool IsFinalized => FinalizedAt is not null;
}
