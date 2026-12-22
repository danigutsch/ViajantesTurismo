namespace ViajantesTurismo.AppHost.Tests.Admin.Api.Infrastructure.Documents;

/// <summary>Assertions on an audit row read through the API tests.</summary>
internal static class DocumentAuditEntryShouldExtensions
{
    /// <summary>Asserts that the row says the operation was rejected for the reason.</summary>
    public static void ShouldRecordRejection(this DocumentAuditEntry audit, string operation, string reason)
    {
        audit.Operation.ShouldBe(operation);
        audit.Outcome.ShouldBe("Rejected");
        audit.ReasonCode.ShouldBe(reason);
    }

    /// <summary>Checks that exactly one row is for the operation, and that it says the operation was rejected for the reason.</summary>
    /// <returns>The row of the rejection.</returns>
    public static DocumentAuditEntry ShouldHaveSingleRejection(
        this IEnumerable<DocumentAuditEntry> audits,
        string operation,
        string reason)
    {
        var audit = audits.ShouldHaveSingleItem(entry => entry.Operation == operation);
        audit.ShouldRecordRejection(operation, reason);
        return audit;
    }

    /// <summary>Asserts which document, booking and revision the row names; null says the row names none.</summary>
    public static void ShouldBeAbout(this DocumentAuditEntry audit, Guid? documentId, Guid? bookingId, int? revision)
    {
        audit.DocumentId.ShouldBe(documentId);
        audit.BookingId.ShouldBe(bookingId);
        audit.DocumentRevision.ShouldBe(revision);
    }

    /// <summary>Asserts that the row names the actor and carries a correlation id.</summary>
    public static void ShouldBeAttributedTo(this DocumentAuditEntry audit, string actorId)
    {
        audit.ActorId.ShouldBe(actorId);
        string.IsNullOrWhiteSpace(audit.CorrelationId).ShouldBeFalse();
    }

    /// <summary>Asserts that the row is retained for 24 months after it occurred.</summary>
    public static void ShouldBeRetainedForTwentyFourMonths(this DocumentAuditEntry audit) =>
        audit.RetentionExpiresAt.ShouldBe(audit.OccurredAtUtc.AddMonths(24));
}
