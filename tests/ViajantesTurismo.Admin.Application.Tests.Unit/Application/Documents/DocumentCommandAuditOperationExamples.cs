using SharedKernel.Idempotency;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Pairs each audited document command with the operation its audit evidence must name.</summary>
internal static class DocumentCommandAuditOperationExamples
{
    private static readonly DateTimeOffset BackupPoint = new(2026, 11, 1, 2, 0, 0, TimeSpan.Zero);

    /// <summary>Builds a restore replay command over an empty history export.</summary>
    public static ReplayDocumentDispositionHistoryExportCommand Replay() => new(
        BackupPoint,
        new DocumentDispositionHistoryExportDto
        {
            Format = "private-format-name",
            FormatVersion = 1,
            ExportedAt = BackupPoint.AddHours(1),
            Since = BackupPoint,
            Watermark = new GetDocumentDispositionWatermarkDto
            {
                Id = Guid.CreateVersion7(),
                CompleteThrough = BackupPoint.AddHours(1),
                RecordedBy = "private-recorder",
                RecordedAt = BackupPoint.AddHours(1),
            },
            EntryCount = 0,
            ContentSha256 = new string('a', 64),
            Entries = [],
        },
        DocumentAuditTestData.CreateContext());

    /// <summary>Gets a getter for the audit operation of each command with the expected operation.</summary>
    public static TheoryData<Func<DocumentAuditOperation>, DocumentAuditOperation> All()
    {
        var context = DocumentAuditTestData.CreateContext();
        var documentId = Guid.CreateVersion7();
        var key = IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));
        return new TheoryData<Func<DocumentAuditOperation>, DocumentAuditOperation>
        {
            { () => new AcknowledgeDocumentChangesCommand(documentId, context).AuditOperation, DocumentAuditOperation.AcknowledgeChanges },
            { () => new ApproveDocumentCommand(documentId, context).AuditOperation, DocumentAuditOperation.Approve },
            { () => new FinalizeDocumentCommand(documentId, context).AuditOperation, DocumentAuditOperation.Finalize },
            { () => new UpdateDocumentFieldCommand(documentId, "greeting", "Hello", context).AuditOperation, DocumentAuditOperation.UpdateField },
            {
                () => new VoidDocumentCommand(documentId, DocumentVoidReason.AdministrativeVoid, context).AuditOperation,
                DocumentAuditOperation.Void
            },
            { () => new GenerateContractDraftCommand(Guid.CreateVersion7(), context, key).AuditOperation, DocumentAuditOperation.Generate },
            {
                () => new ExportDocumentDispositionHistoryCommand(null, context).AuditOperation,
                DocumentAuditOperation.ExportDispositionHistory
            },
            { () => Replay().AuditOperation, DocumentAuditOperation.ReplayDispositionHistory },
        };
    }
}
