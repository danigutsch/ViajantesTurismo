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
}
