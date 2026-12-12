using SharedKernel.DispositionHold;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents.Holds;

/// <summary>Requests the release of a disposition hold on a document lineage; with two or more active staff members a different member must approve it.</summary>
/// <param name="DocumentId">Any revision of the lineage the hold belongs to.</param>
/// <param name="HoldId">The hold to release.</param>
/// <param name="RequestId">The release request identifier chosen by the caller.</param>
/// <param name="ReasonCode">The opaque reason code recorded with the release.</param>
/// <param name="AuditContext">The trusted opaque actor and correlation ids; never taken from a request body.</param>
public sealed record ReleaseDocumentHoldCommand(Guid DocumentId, Guid HoldId, Guid RequestId, string ReasonCode, DocumentAuditContext AuditContext)
    : DocumentRejectionAuditedCommand<Result<Hold>>(AuditContext)
{
    /// <inheritdoc />
    public override DocumentAuditOperation AuditOperation => DocumentAuditOperation.ReleaseHold;
}
