using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Documents;

/// <summary>Names what a test expects of a recorded document audit entry.</summary>
internal static class DocumentAuditShouldExtensions
{
    /// <summary>Asserts that the entry records a rejected attempt of the operation for the reason, against the given document, booking and revision.</summary>
    /// <param name="audit">The recorded entry.</param>
    /// <param name="operation">The attempted operation.</param>
    /// <param name="reason">The reason the attempt was rejected.</param>
    /// <param name="documentId">The document it names, or null when it names none.</param>
    /// <param name="bookingId">The booking it names, or null when it names none.</param>
    /// <param name="revision">The document revision it names, or null when it names none.</param>
    public static void ShouldBeRejected(
        this DocumentAuditRecord audit,
        DocumentAuditOperation operation,
        DocumentAuditReasonCode reason,
        Guid? documentId,
        Guid? bookingId,
        int? revision)
    {
        ArgumentNullException.ThrowIfNull(audit);

        audit.Operation.ShouldBe(operation);
        audit.Outcome.ShouldBe(DocumentAuditOutcome.Rejected);
        audit.ReasonCode.ShouldBe(reason);
        audit.DocumentId.ShouldBe(documentId);
        audit.BookingId.ShouldBe(bookingId);
        audit.DocumentRevision.ShouldBe(revision);
    }

    /// <summary>Asserts that the entry names the actor and carries a correlation identifier.</summary>
    /// <param name="audit">The recorded entry.</param>
    /// <param name="actorId">The actor who made the attempt.</param>
    public static void ShouldBeAttributedTo(this DocumentAuditRecord audit, string actorId)
    {
        ArgumentNullException.ThrowIfNull(audit);

        audit.ActorId.ShouldBe(actorId);
        string.IsNullOrWhiteSpace(audit.CorrelationId).ShouldBeFalse();
    }
}
