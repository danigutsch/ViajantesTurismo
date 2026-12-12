using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Purges document idempotency entries once their replay window has elapsed, except those of a held lineage.</summary>
public sealed class PurgeExpiredDocumentIdempotencyEntriesCommandHandler(
    IDocumentIdempotencyRetentionStore retentionStore,
    IDocumentPurgeEvidenceStore evidenceStore,
    IUnitOfWork unitOfWork,
    DocumentHoldGate holdGate,
    TimeProvider timeProvider) : ICommandHandler<PurgeExpiredDocumentIdempotencyEntriesCommand, Result<DocumentPurgeCounts>>
{
    /// <summary>
    /// Removes expired, unheld document idempotency entries, saves counts-only evidence of the run with the removal and returns the
    /// purged and held counts. An unknown hold state fails the purge before it removes anything.
    /// </summary>
    public async ValueTask<Result<DocumentPurgeCounts>> Handle(PurgeExpiredDocumentIdempotencyEntriesCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var now = timeProvider.GetUtcNow();
        var counts = await retentionStore.PurgeExpiredEntries(
            now - DocumentCommandIdempotency.ReplayWindow, holdGate.FindHeldLineages, ct);
        var evidence = DocumentRetentionPurgeRecord.Create(
            DocumentRetentionPurgeKind.IdempotencyEntries, counts.Purged, counts.Held, DocumentRetentionPurgeOutcome.Succeeded, now.UtcDateTime);
        if (evidence.IsFailure)
        {
            return evidence.ConvertError<DocumentRetentionPurgeRecord, DocumentPurgeCounts>();
        }

        evidenceStore.Add(evidence.Value);
        await unitOfWork.SaveEntities(ct);
        return Result.Ok(counts);
    }
}
