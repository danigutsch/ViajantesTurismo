namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>The recorded finalization of a document revision: which revision was sealed, with which content digest and when.</summary>
/// <param name="RevisionId">The finalized revision.</param>
/// <param name="DocumentLineageId">Its lineage.</param>
/// <param name="ContentSha256">The lowercase hexadecimal SHA-256 digest of the sealed artifact.</param>
/// <param name="FinalizedAt">When the revision was finalized, in UTC.</param>
public sealed record DocumentFinalizationRecord(Guid RevisionId, Guid DocumentLineageId, string ContentSha256, DateTimeOffset FinalizedAt);
