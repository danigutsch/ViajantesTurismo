using SharedKernel.Idempotency;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Identifies one document operation: the caller's key with its scope, the template and the lineage that owns the entry.</summary>
/// <param name="Scope">The resource-specific operation scope.</param>
/// <param name="Key">The caller-supplied idempotency key.</param>
/// <param name="TemplateId">The requested template identifier.</param>
/// <param name="TemplateVersion">The requested template version.</param>
/// <param name="LineageId">
/// The document lineage recorded as the retention owner of the entry, so a hold on the lineage keeps the entry after the
/// revisions were purged; <see langword="null"/> when the document to regenerate does not exist.
/// </param>
/// <param name="KeyConflict">The evidence to record when the key was already used for other inputs.</param>
internal sealed record DocumentCommandOperation(
    IdempotencyScope Scope,
    IdempotencyKey Key,
    string TemplateId,
    string TemplateVersion,
    Guid? LineageId,
    DocumentRejectionAudit KeyConflict);
