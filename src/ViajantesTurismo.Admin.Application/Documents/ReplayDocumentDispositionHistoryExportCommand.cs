using SharedKernel.Mediator.Transactions;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Requests that a restored Admin database replay a disposition history export taken from the database it replaces.</summary>
/// <param name="BackupPoint">The backup's recovery point, taken from the backup's own metadata.</param>
/// <param name="Export">The export file as received; the handler checks it before anything changes.</param>
/// <param name="AuditContext">The authenticated actor and the request correlation.</param>
public sealed record ReplayDocumentDispositionHistoryExportCommand(
    DateTimeOffset BackupPoint,
    DocumentDispositionHistoryExportDto Export,
    DocumentAuditContext AuditContext)
    : DocumentRejectionAuditedCommand<Result<GetDocumentDispositionReplayDto>>(AuditContext), ITransactionLockDeclaration
{
    private const string ReplayLock = "admin:document-disposition-history-replay";

    /// <inheritdoc />
    public override DocumentAuditOperation AuditOperation => DocumentAuditOperation.ReplayDispositionHistory;

    IReadOnlyList<string> ITransactionLockDeclaration.TransactionLocks => [ReplayLock];

    /// <inheritdoc />
    public override string ToString() => "ReplayDocumentDispositionHistoryExportCommand [redacted]";
}
