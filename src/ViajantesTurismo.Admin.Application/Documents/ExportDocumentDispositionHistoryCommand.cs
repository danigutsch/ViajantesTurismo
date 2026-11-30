using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Requests the disposition history up to its latest completeness watermark as an export file.</summary>
/// <param name="Since">The earliest occurrence instant to include, in UTC, or null for the whole history.</param>
/// <param name="AuditContext">The authenticated actor and the request correlation.</param>
public sealed record ExportDocumentDispositionHistoryCommand(DateTimeOffset? Since, DocumentAuditContext AuditContext)
    : DocumentRejectionAuditedCommand<Result<DocumentDispositionHistoryExportDto>>(AuditContext)
{
    /// <inheritdoc />
    public override DocumentAuditOperation AuditOperation => DocumentAuditOperation.ExportDispositionHistory;
}
