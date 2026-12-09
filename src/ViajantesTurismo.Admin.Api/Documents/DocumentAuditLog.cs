using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Api.Documents;

/// <summary>Log messages of the document audit boundary. They carry no document content and no identifier of a person.</summary>
internal static partial class DocumentAuditLog
{
    /// <summary>Records that an audit record could not be written, so the document operation was refused.</summary>
    [LoggerMessage(
        EventId = 1,
        EventName = nameof(DocumentAuditNotRecorded),
        Level = LogLevel.Error,
        Message = "A document {Operation} audit record could not be written; the operation was refused. Reason: {Reason}")]
    public static partial void DocumentAuditNotRecorded(this ILogger logger, DocumentAuditOperation operation, string? reason);
}
