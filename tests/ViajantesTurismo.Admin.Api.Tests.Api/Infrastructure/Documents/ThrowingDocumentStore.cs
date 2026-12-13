using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Documents;

/// <summary>Document store whose document lookup fails with the supplied exception.</summary>
/// <param name="exception">The exception returned by the failed document lookup.</param>
internal sealed class ThrowingDocumentStore(Exception exception) : IDocumentStore
{
    private readonly Exception exception = exception ?? throw new ArgumentNullException(nameof(exception));

    /// <summary>Accepts the document without storing it.</summary>
    public Task Save(TravelDocument document, CancellationToken ct) => Task.CompletedTask;

    /// <summary>Returns a task faulted with the configured exception.</summary>
    public Task<TravelDocument?> GetByDocumentId(Guid documentId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromException<TravelDocument?>(exception);
    }

    /// <summary>Returns a task faulted with the configured exception.</summary>
    public Task<ReadOnlyMemory<byte>?> ReadFinalizedArtifactContent(Guid documentId, CancellationToken ct) =>
        Task.FromException<ReadOnlyMemory<byte>?>(exception);

    /// <summary>Purges nothing and returns zero.</summary>
    public Task<DocumentPurgeCounts> PurgeExpiredDrafts(DateTimeOffset now, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(new DocumentPurgeCounts(0, 0));
    }
}
