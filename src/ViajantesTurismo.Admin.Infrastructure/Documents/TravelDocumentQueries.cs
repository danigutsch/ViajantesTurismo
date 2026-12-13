using Microsoft.EntityFrameworkCore;
using SharedKernel.DocumentWorkflow.EntityFrameworkCore;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>Reads travel documents together with their lineage, without sealed artifact bodies.</summary>
internal static class TravelDocumentQueries
{
    /// <summary>Connects the stored document to its stored lineage, or returns null when either is gone.</summary>
    /// <param name="documents">The documents of the context that also read the lineage.</param>
    /// <param name="persisted">The outcome of reading the lineage. A purge can remove the document after this read.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <exception cref="InvalidOperationException">Thrown when the stored lineage is inconsistent.</exception>
    public static async Task<TravelDocument?> Attach(
        this IQueryable<TravelDocument> documents, Result<PersistedDocumentLineage> persisted, CancellationToken ct)
    {
        if (persisted.Status == ResultStatus.NotFound)
        {
            return null;
        }

        var stored = persisted.Required();
        var document = await documents.Include(document => document.Revisions)
            .SingleOrDefaultAsync(document => document.Id == stored.Lineage.Id, ct);
        document?.Attach(stored.Lineage, stored.Version);
        return document;
    }
}
