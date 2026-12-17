namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>The sealed bytes of a finalized revision that persistence has not stored yet.</summary>
/// <param name="RevisionId">The revision that sealed the bytes.</param>
/// <param name="Content">The sealed bytes.</param>
public sealed record PendingDocumentArtifact(Guid RevisionId, ReadOnlyMemory<byte> Content);
