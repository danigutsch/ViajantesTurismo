using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Records that a document audit purge removed nothing.</summary>
/// <param name="AuditContext">The opaque system identity and correlation id of the purge that failed.</param>
/// <param name="Outcome">Refused when the hold state was unknown, and rejected for any other failure.</param>
public sealed record RecordFailedDocumentAuditPurgeCommand(DocumentAuditContext AuditContext, DocumentAuditOutcome Outcome) : ICommand<Result>;
