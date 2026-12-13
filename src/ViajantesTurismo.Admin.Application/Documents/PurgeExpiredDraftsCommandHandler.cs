using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Purges only document revisions eligible under draft retention policy and not restrained by a hold.</summary>
public sealed class PurgeExpiredDraftsCommandHandler(
    IDocumentStore documentStore,
    IDocumentPurgeEvidenceStore evidenceStore,
    IUnitOfWork unitOfWork,
    DocumentHoldGate holdGate,
    TimeProvider timeProvider) : ICommandHandler<PurgeExpiredDraftsCommand, Result<DocumentPurgeCounts>>
{
    /// <summary>
    /// Removes expired unfinalized drafts of unheld lineages, saves counts-only evidence of the run with the removal and returns the
    /// purged and held counts. An unknown hold state fails the purge before it removes anything.
    /// </summary>
    public async ValueTask<Result<DocumentPurgeCounts>> Handle(PurgeExpiredDraftsCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var now = timeProvider.GetUtcNow();
        var counts = await documentStore.PurgeExpiredDrafts(now.UtcDateTime, holdGate.FindHeldLineages, ct);
        var evidence = DocumentRetentionPurgeRecord.Create(
            DocumentRetentionPurgeKind.Drafts, counts.Purged, counts.Held, DocumentRetentionPurgeOutcome.Succeeded, now.UtcDateTime);
        if (evidence.IsFailure)
        {
            return evidence.ConvertError<DocumentRetentionPurgeRecord, DocumentPurgeCounts>();
        }

        evidenceStore.Add(evidence.Value);
        await unitOfWork.SaveEntities(ct);
        return Result.Ok(counts);
    }
}
