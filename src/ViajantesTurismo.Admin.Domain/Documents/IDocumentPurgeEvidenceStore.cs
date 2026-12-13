namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>Persists counts-only evidence of draft and idempotency retention purge runs.</summary>
public interface IDocumentPurgeEvidenceStore
{
    /// <summary>Stages purge evidence for insertion on the next save.</summary>
    void Add(DocumentRetentionPurgeRecord record);
}
