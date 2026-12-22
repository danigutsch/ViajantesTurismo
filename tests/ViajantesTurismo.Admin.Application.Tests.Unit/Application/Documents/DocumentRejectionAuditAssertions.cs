using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Assertions on the rejection evidence a document command defers.</summary>
internal static class DocumentRejectionAuditAssertions
{
    /// <summary>Asserts that evidence was deferred for the reason.</summary>
    public static void ShouldRecord(this DocumentRejectionAudit? audit, DocumentAuditReasonCode reason) =>
        audit.ShouldNotBeNull().ReasonCode.ShouldBe(reason);

    /// <summary>Asserts a missing-document rejection that identifies no document, revision, lineage or booking.</summary>
    public static void ShouldBeRedactedNotFound(this DocumentRejectionAudit? audit)
    {
        var recorded = audit.ShouldNotBeNull();
        recorded.ReasonCode.ShouldBe(DocumentAuditReasonCode.DocumentNotFound);
        recorded.DocumentId.ShouldBeNull();
        recorded.BookingId.ShouldBeNull();
        recorded.DocumentRevision.ShouldBeNull();
        recorded.DocumentLineageId.ShouldBeNull();
    }

    /// <summary>Asserts evidence for the reason that identifies the document.</summary>
    public static void ShouldRecordForDocument(this DocumentRejectionAudit? audit, DocumentAuditReasonCode reason, Guid documentId)
    {
        var recorded = audit.ShouldNotBeNull();
        recorded.ReasonCode.ShouldBe(reason);
        recorded.DocumentId.ShouldBe(documentId);
    }

    /// <summary>Asserts evidence that identifies only the booking.</summary>
    public static void ShouldRecordForBooking(this DocumentRejectionAudit? audit, DocumentAuditReasonCode reason, Guid bookingId)
    {
        var recorded = audit.ShouldNotBeNull();
        recorded.ReasonCode.ShouldBe(reason);
        recorded.DocumentId.ShouldBeNull();
        recorded.BookingId.ShouldBe(bookingId);
        recorded.DocumentRevision.ShouldBeNull();
    }

    /// <summary>Asserts evidence that identifies the revision, its number and its booking.</summary>
    public static void ShouldRecordForRevision(
        this DocumentRejectionAudit? audit, DocumentAuditReasonCode reason, TravelDocument document, DocumentRevision revision)
    {
        var recorded = audit.ShouldNotBeNull();
        recorded.ReasonCode.ShouldBe(reason);
        recorded.DocumentId.ShouldBe(revision.Id);
        recorded.BookingId.ShouldBe(document.BookingId);
        recorded.DocumentRevision.ShouldBe(revision.Number);
    }
}
