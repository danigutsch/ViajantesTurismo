using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>
/// Replays a disposition history export into a restored database after checking the file's format, entry count, content
/// hash, authentication tag and entries, and records the replay in the document audit trail. A file that fails a check, or that ends before the
/// completeness point the database already records, changes nothing. A repeated replay of the same file changes nothing.
/// </summary>
public sealed class ReplayDocumentDispositionHistoryExportCommandHandler(
    IDocumentDispositionHistoryStore history,
    IDocumentRestoreReplayTarget target,
    DocumentAuditWriter auditWriter,
    DocumentDispositionHistorySigning signing)
    : ICommandHandler<ReplayDocumentDispositionHistoryExportCommand, Result<GetDocumentDispositionReplayDto>>
{
    /// <summary>Applies the entries the restore lacks, saves them with the watermark and the audit record, and returns the summary.</summary>
    public async ValueTask<Result<GetDocumentDispositionReplayDto>> Handle(ReplayDocumentDispositionHistoryExportCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(command.Export);
        command.ClearRejectionAudit();
        if (command.AuditContext is null)
        {
            return DocumentAuditErrors.AuditContextRequired().ConvertError<GetDocumentDispositionReplayDto>();
        }

        if (signing.KeyRing is not { } keyRing)
        {
            return Reject(command, DocumentDispositionHistoryErrors.SigningKeyNotConfigured().ConvertError<GetDocumentDispositionReplayDto>());
        }

        var opened = DocumentDispositionHistoryExportMapper.MapToExport(command.Export)?.Open(keyRing)
            ?? DocumentDispositionHistoryErrors.ExportInconsistent().ConvertError<DocumentDispositionHistorySnapshot>();
        if (opened.IsFailure)
        {
            return Reject(command, opened.ConvertError<DocumentDispositionHistorySnapshot, GetDocumentDispositionReplayDto>());
        }

        var run = await DocumentRestoreReplay.Run(history, target, command.BackupPoint, opened.Value, ct);
        if (run.IsFailure)
        {
            return Reject(command, run.ConvertError<DocumentRestoreReplayRun, GetDocumentDispositionReplayDto>());
        }

        var audit = await auditWriter.AddDispositionHistory(
            command.AuditContext, DocumentAuditOperation.ReplayDispositionHistory, DocumentAuditReasonCode.ManualOperation, ct);
        return audit.IsFailure ? audit.ConvertError<GetDocumentDispositionReplayDto>() : Result.Ok(Summarize(run.Value));
    }

    private static Result<GetDocumentDispositionReplayDto> Reject(
        ReplayDocumentDispositionHistoryExportCommand command, Result<GetDocumentDispositionReplayDto> rejection)
    {
        command.DeferRejectionAudit(
            rejection.Status == ResultStatus.Invalid ? DocumentAuditReasonCode.ValidationRejected : DocumentAuditReasonCode.StateConflict);
        return rejection;
    }

    private static GetDocumentDispositionReplayDto Summarize(DocumentRestoreReplayRun run) => new()
    {
        CompleteThrough = run.Report.CompleteThrough,
        Applied = run.Report.Applied,
        AlreadyApplied = run.Report.AlreadyApplied,
        AlreadyPresent = run.Report.AlreadyPresent,
        RegenerationRequired = run.Report.RegenerationRequired,
        Kinds =
        [
            .. run.Outcomes
                .GroupBy(applied => applied.Kind.ToString(), StringComparer.Ordinal)
                .OrderBy(kind => kind.Key, StringComparer.Ordinal)
                .Select(kind => new DocumentDispositionReplayKindDto
                {
                    Kind = kind.Key,
                    Applied = kind.Count(applied => applied.Outcome == DocumentReplayOutcome.Applied),
                    AlreadyApplied = kind.Count(applied => applied.Outcome == DocumentReplayOutcome.AlreadyApplied),
                    RegenerationRequired = kind.Count(applied => applied.Outcome == DocumentReplayOutcome.RegenerationRequired),
                }),
        ],
        RegenerationLineageIds = run.RegenerationLineageIds,
    };
}
