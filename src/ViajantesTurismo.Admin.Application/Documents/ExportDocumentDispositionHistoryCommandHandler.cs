using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>
/// Exports the disposition history that the latest completeness watermark covers and records the export in the document
/// audit trail. The export changes no history. Where the file is kept is the deployment's decision.
/// </summary>
public sealed class ExportDocumentDispositionHistoryCommandHandler(
    IDocumentDispositionHistoryStore history,
    DocumentAuditWriter auditWriter,
    TimeProvider timeProvider) : ICommandHandler<ExportDocumentDispositionHistoryCommand, Result<DocumentDispositionHistoryExportDto>>
{
    /// <summary>
    /// Returns the export, a validation failure for a start that is not UTC, or the conflict of history without a watermark
    /// or with more entries than one file may hold.
    /// </summary>
    public async ValueTask<Result<DocumentDispositionHistoryExportDto>> Handle(ExportDocumentDispositionHistoryCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        command.ClearRejectionAudit();
        if (command.AuditContext is null)
        {
            return DocumentAuditErrors.AuditContextRequired().ConvertError<DocumentDispositionHistoryExportDto>();
        }

        var since = command.Since ?? DateTimeOffset.UnixEpoch;
        if (since.Offset != TimeSpan.Zero)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.ValidationRejected);
            return DocumentDispositionHistoryErrors.SnapshotStartNotUtc().ConvertError<DocumentDispositionHistoryExportDto>();
        }

        var export = DocumentDispositionHistoryExport.From(await history.ReadSnapshot(since, ct), timeProvider.GetUtcNow());
        if (export.IsFailure)
        {
            command.DeferRejectionAudit(DocumentAuditReasonCode.StateConflict);
            return export.ConvertError<DocumentDispositionHistoryExport, DocumentDispositionHistoryExportDto>();
        }

        var audit = await auditWriter.AddDispositionHistory(
            command.AuditContext, DocumentAuditOperation.ExportDispositionHistory, DocumentAuditReasonCode.None, ct);
        return audit.IsFailure
            ? audit.ConvertError<DocumentDispositionHistoryExportDto>()
            : Result.Ok(DocumentDispositionHistoryExportMapper.MapToDto(export.Value));
    }
}
