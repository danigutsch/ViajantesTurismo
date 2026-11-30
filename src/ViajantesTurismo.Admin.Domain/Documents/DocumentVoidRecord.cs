namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>The recorded void of a finalized document revision: which revision was voided, why and when.</summary>
/// <param name="RevisionId">The voided revision.</param>
/// <param name="DocumentLineageId">Its lineage.</param>
/// <param name="Reason">The classified reason of the void.</param>
/// <param name="VoidedAt">When the revision was voided, in UTC.</param>
public sealed record DocumentVoidRecord(Guid RevisionId, Guid DocumentLineageId, DocumentVoidReason Reason, DateTimeOffset VoidedAt);
