using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.Documents;

/// <summary>Assertions on the purge evidence a document audit store recorded.</summary>
internal static class DocumentAuditPurgeAssertions
{
    /// <summary>Asserts that the store recorded exactly one purge, and that it was rejected.</summary>
    public static void ShouldHaveRecordedOneRejectedPurge(this FakeDocumentAuditStore store)
    {
        ArgumentNullException.ThrowIfNull(store);

        store.PurgeRecords.ShouldHaveSingleItem().Outcome.ShouldBe(DocumentAuditOutcome.Rejected);
    }
}
