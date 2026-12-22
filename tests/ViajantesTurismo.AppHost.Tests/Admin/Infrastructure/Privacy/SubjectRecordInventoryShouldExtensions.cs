using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Privacy;

/// <summary>Assertions on the records that Admin holds about one data subject.</summary>
internal static class SubjectRecordInventoryShouldExtensions
{
    /// <summary>Asserts that the inventory links exactly the document revisions with the given numbers, in ascending order.</summary>
    public static void ShouldHaveDocumentRevisions(this SubjectRecordInventory inventory, int[] revisions)
    {
        ArgumentNullException.ThrowIfNull(inventory);

        inventory.Documents.Select(document => document.Revision).Order().ToArray().ShouldBe(revisions);
    }
}
