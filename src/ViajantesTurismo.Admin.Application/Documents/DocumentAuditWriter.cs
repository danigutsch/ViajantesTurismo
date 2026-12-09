using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Adds metadata-only audit records to the current document unit of work.</summary>
public sealed class DocumentAuditWriter(
    IDocumentAuditStore auditStore,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    /// <summary>
    /// Adds and persists an audit record when trusted request metadata is available. A rejection because the document
    /// was not found records no resource identifiers, so every record that names a document can be tied to its lineage.
    /// </summary>
    public async Task<Result> Add(
        DocumentAuditContext auditContext,
        DocumentAuditOperation operation,
        Guid? documentId,
        Guid? bookingId,
        int? documentRevision,
        DocumentAuditOutcome outcome,
        DocumentAuditReasonCode reasonCode,
        CancellationToken ct) => await Add(
            auditContext,
            operation,
            documentId,
            bookingId,
            null,
            documentRevision,
            outcome,
            reasonCode,
            ct);

    /// <summary>
    /// Adds and persists an audit record that names either the booking of a booking document or the tour of a tour
    /// document, so every record that names a document can be tied to its source.
    /// </summary>
    public async Task<Result> Add(
        DocumentAuditContext auditContext,
        DocumentAuditOperation operation,
        Guid? documentId,
        Guid? bookingId,
        Guid? tourId,
        int? documentRevision,
        DocumentAuditOutcome outcome,
        DocumentAuditReasonCode reasonCode,
        CancellationToken ct) => await Persist(
            auditContext,
            operation,
            new AuditResource(documentId, bookingId, tourId, documentRevision, null),
            outcome,
            reasonCode,
            null,
            null,
            ct);

    /// <summary>Persists rejection evidence with the lineage captured by the command.</summary>
    public async Task<Result> AddRejected(
        DocumentAuditContext auditContext,
        DocumentAuditOperation operation,
        DocumentRejectionAudit rejection,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(rejection);
        return await Persist(
            auditContext,
            operation,
            new AuditResource(rejection.DocumentId, rejection.BookingId, rejection.TourId, rejection.DocumentRevision, rejection.DocumentLineageId),
            DocumentAuditOutcome.Rejected,
            rejection.ReasonCode,
            rejection.HoldId,
            rejection.HoldBasis,
            ct);
    }

    /// <summary>
    /// Adds and persists a hold audit record naming the hold and its basis, so the record commits with whatever the
    /// current unit of work already staged.
    /// </summary>
    public async Task<Result> AddHold(
        DocumentAuditContext auditContext,
        DocumentAuditOperation operation,
        Guid documentId,
        Guid? holdId,
        string? holdBasis,
        DocumentAuditOutcome outcome,
        DocumentAuditReasonCode reasonCode,
        CancellationToken ct) => await Persist(
            auditContext,
            operation,
            new AuditResource(documentId, null, null, null, null),
            outcome,
            reasonCode,
            holdId,
            holdBasis,
            ct);

    /// <summary>
    /// Adds a record for an operation on the disposition history as a whole, such as its export or its replay into a
    /// restore. The record names no document.
    /// </summary>
    public async Task<Result> AddDispositionHistory(
        DocumentAuditContext auditContext,
        DocumentAuditOperation operation,
        DocumentAuditReasonCode reasonCode,
        CancellationToken ct) => await Persist(
            auditContext,
            operation,
            new AuditResource(null, null, null, null, null),
            DocumentAuditOutcome.Succeeded,
            reasonCode,
            null,
            null,
            ct);

    private async Task<Result> Persist(
        DocumentAuditContext auditContext,
        DocumentAuditOperation operation,
        AuditResource resource,
        DocumentAuditOutcome outcome,
        DocumentAuditReasonCode reasonCode,
        Guid? holdId,
        string? holdBasis,
        CancellationToken ct)
    {
        if (auditContext is null)
        {
            return DocumentAuditErrors.AuditContextRequired();
        }

        var unresolvedDocument = outcome == DocumentAuditOutcome.Rejected && reasonCode == DocumentAuditReasonCode.DocumentNotFound;
        var recordResult = DocumentAuditRecord.Create(
            auditContext.ActorId,
            unresolvedDocument ? null : resource.DocumentId,
            unresolvedDocument ? null : resource.BookingId,
            unresolvedDocument ? null : resource.DocumentRevision,
            operation,
            outcome,
            reasonCode,
            auditContext.CorrelationId,
            timeProvider.GetUtcNow().UtcDateTime,
            holdId,
            holdBasis,
            unresolvedDocument ? null : resource.TourId);
        if (recordResult.IsFailure)
        {
            return recordResult.ConvertError();
        }

        auditStore.Add(recordResult.Value, unresolvedDocument ? null : resource.DocumentLineageId);
        await unitOfWork.SaveEntities(ct);
        return Result.Ok();
    }

    private sealed record AuditResource(Guid? DocumentId, Guid? BookingId, Guid? TourId, int? DocumentRevision, Guid? DocumentLineageId);
}
