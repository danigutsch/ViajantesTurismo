using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>The parts of an audit record, starting as a valid successful read of a booking document.</summary>
internal sealed record DocumentAuditRecordDraft
{
    /// <summary>Gets the actor id.</summary>
    public string ActorId { get; init; } = "9c5ff2e6-8b35-4f78-9df3-ef15af8e92a4";

    /// <summary>Gets the document id.</summary>
    public Guid? DocumentId { get; init; } = Guid.CreateVersion7();

    /// <summary>Gets the booking id.</summary>
    public Guid? BookingId { get; init; } = Guid.CreateVersion7();

    /// <summary>Gets the document revision number.</summary>
    public int? Revision { get; init; } = 1;

    /// <summary>Gets the audited operation.</summary>
    public DocumentAuditOperation Operation { get; init; } = DocumentAuditOperation.Read;

    /// <summary>Gets the outcome.</summary>
    public DocumentAuditOutcome Outcome { get; init; } = DocumentAuditOutcome.Succeeded;

    /// <summary>Gets the reason code.</summary>
    public DocumentAuditReasonCode ReasonCode { get; init; } = DocumentAuditReasonCode.None;

    /// <summary>Gets the correlation id.</summary>
    public string CorrelationId { get; init; } = "9a3ca841b4354928861c660a6e4e1b99";

    /// <summary>Gets the time the operation occurred.</summary>
    public DateTime OccurredAtUtc { get; init; } = new(2026, 7, 16, 8, 30, 0, DateTimeKind.Utc);

    /// <summary>Gets the hold id.</summary>
    public Guid? HoldId
    {
        get; init;
    }

    /// <summary>Gets the hold basis.</summary>
    public string? HoldBasis
    {
        get; init;
    }

    /// <summary>Starts a successful hold operation, which names the document and the hold but no booking or revision.</summary>
    public static DocumentAuditRecordDraft OfHold(DocumentAuditOperation operation, DocumentAuditReasonCode reasonCode, Guid holdId) => new()
    {
        ActorId = "actor-0001",
        BookingId = null,
        Revision = null,
        Operation = operation,
        ReasonCode = reasonCode,
        HoldId = holdId,
        HoldBasis = "LegalClaim",
    };

    /// <summary>Creates the audit record from these parts and returns the result of the domain.</summary>
    public Result<DocumentAuditRecord> Create() => DocumentAuditRecord.Create(
        ActorId, DocumentId, BookingId, Revision, Operation, Outcome, ReasonCode, CorrelationId, OccurredAtUtc, HoldId, HoldBasis);
}
