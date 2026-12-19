using SharedKernel.AuditTrail;
using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>
/// Stages the evidence of each document lifecycle operation in the unit of work that saves it: an audit record for what staff did, and a
/// disposition history entry for a removed draft.
/// </summary>
/// <param name="dbContext">The write context that saves the document.</param>
internal sealed class DocumentLifecycleAuditTrailSink(AdminWriteDbContext dbContext) : IAuditTrailSink<DocumentLifecycleAuditEntry>
{
    /// <inheritdoc />
    public async ValueTask Append(DocumentLifecycleAuditEntry entry, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(entry);

        switch (entry.Operation)
        {
            case DocumentLifecycleOperation.PurgeDraft:
                DocumentDispositionHistoryLog.Record(
                    dbContext, DocumentDispositionEntry.DraftRevisionPurged(entry.RevisionId, entry.LineageId, At(entry)));
                break;
            case DocumentLifecycleOperation.DiscardDraft when entry.ReasonCode == DraftDiscardReasons.Erasure:
                DocumentDispositionHistoryLog.Record(
                    dbContext, DocumentDispositionEntry.DraftRevisionErased(entry.RevisionId, entry.LineageId, At(entry)));
                break;
            case DocumentLifecycleOperation.DiscardDraft when entry.ReasonCode == DraftDiscardReasons.RestoreReplay:
                // WHY: The replay copies the recorded removal into the history of the restore.
                break;
            default:
                await StageAuditRecord(entry, ct);
                break;
        }
    }

    private async Task StageAuditRecord(DocumentLifecycleAuditEntry entry, CancellationToken ct)
    {
        var document = await dbContext.TravelDocuments.FindAsync([entry.LineageId], ct)
            ?? throw new InvalidOperationException("A document lifecycle operation names no stored travel document.");
        var (operation, reason) = Describe(entry.Operation);
        var record = DocumentAuditRecord.Create(
            entry.ActorPseudonym,
            entry.RevisionId,
            document.BookingId,
            entry.RevisionNumber,
            operation,
            DocumentAuditOutcome.Succeeded,
            reason,
            entry.CorrelationId,
            entry.OccurredAtUtc,
            tourId: document.TourId);
        if (record.IsFailure)
        {
            throw new InvalidOperationException("A document lifecycle operation produced invalid audit metadata.");
        }

        dbContext.DocumentAuditRecords.Add(record.Value).Property<Guid?>(DocumentAuditLineage.PropertyName).CurrentValue = entry.LineageId;
    }

    private static (DocumentAuditOperation Operation, DocumentAuditReasonCode Reason) Describe(DocumentLifecycleOperation operation) =>
        operation switch
        {
            DocumentLifecycleOperation.Generate => (DocumentAuditOperation.Generate, DocumentAuditReasonCode.ManualOperation),
            DocumentLifecycleOperation.Regenerate => (DocumentAuditOperation.Regenerate, DocumentAuditReasonCode.ManualRegeneration),
            DocumentLifecycleOperation.BeginReview => (DocumentAuditOperation.BeginReview, DocumentAuditReasonCode.ManualOperation),
            DocumentLifecycleOperation.EditField => (DocumentAuditOperation.UpdateField, DocumentAuditReasonCode.ManualOperation),
            DocumentLifecycleOperation.Approve => (DocumentAuditOperation.Approve, DocumentAuditReasonCode.ManualOperation),
            DocumentLifecycleOperation.RequestChanges => (DocumentAuditOperation.RequestChanges, DocumentAuditReasonCode.ManualOperation),
            DocumentLifecycleOperation.Finalize => (DocumentAuditOperation.Finalize, DocumentAuditReasonCode.ManualFinalize),
            DocumentLifecycleOperation.Supersede => (DocumentAuditOperation.Supersede, DocumentAuditReasonCode.ManualFinalize),
            DocumentLifecycleOperation.Void => (DocumentAuditOperation.Void, DocumentAuditReasonCode.ManualVoid),
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "Unsupported document lifecycle operation."),
        };

    private static DateTimeOffset At(DocumentLifecycleAuditEntry entry) =>
        new(DateTime.SpecifyKind(entry.OccurredAtUtc, DateTimeKind.Utc));
}
