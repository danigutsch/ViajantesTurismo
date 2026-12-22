using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

/// <summary>Assertions on a stored document audit record.</summary>
internal static class DocumentAuditShouldExtensions
{
    /// <summary>Asserts that the record says the operation was rejected for the reason.</summary>
    public static void ShouldRecordRejection(
        this DocumentAuditRecord audit, DocumentAuditOperation operation, DocumentAuditReasonCode reason)
    {
        audit.Operation.ShouldBe(operation);
        audit.Outcome.ShouldBe(DocumentAuditOutcome.Rejected);
        audit.ReasonCode.ShouldBe(reason);
    }

    /// <summary>Asserts that the record says the operation was rejected for the reason on the first revision of the document.</summary>
    public static void ShouldRecordRejectionOfFirstRevision(
        this DocumentAuditRecord audit,
        DocumentAuditOperation operation,
        DocumentAuditReasonCode reason,
        Guid documentId,
        Guid? bookingId)
    {
        audit.ShouldRecordRejection(operation, reason);
        audit.DocumentId.ShouldBe(documentId);
        audit.BookingId.ShouldBe(bookingId);
        audit.DocumentRevision.ShouldBe(1);
    }

    /// <summary>Asserts that the record rejects the actor's operation as not found and names no document or booking.</summary>
    public static void ShouldRecordNotFound(this DocumentAuditRecord audit, DocumentAuditOperation operation, string actorId)
    {
        audit.ShouldRecordRejection(operation, DocumentAuditReasonCode.DocumentNotFound);
        audit.ActorId.ShouldBe(actorId);
        audit.DocumentId.ShouldBeNull();
        audit.BookingId.ShouldBeNull();
        audit.DocumentRevision.ShouldBeNull();
    }

    /// <summary>Asserts that the record says the operation succeeded on the document for the reason.</summary>
    public static void ShouldRecordSuccess(
        this DocumentAuditRecord audit, DocumentAuditOperation operation, DocumentAuditReasonCode reason, Guid documentId)
    {
        audit.Operation.ShouldBe(operation);
        audit.Outcome.ShouldBe(DocumentAuditOutcome.Succeeded);
        audit.ReasonCode.ShouldBe(reason);
        audit.DocumentId.ShouldBe(documentId);
    }
}
