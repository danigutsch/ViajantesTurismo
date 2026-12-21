using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Assertions on what a document command did to the store.</summary>
internal static class DocumentStoreAssertions
{
    /// <summary>Asserts that no document was added or saved.</summary>
    public static void ShouldHaveSavedNothing(this FakeDocumentStore store)
    {
        store.AddedDocuments.ShouldBeEmpty();
        store.SaveCount.ShouldBe(0);
    }

    /// <summary>Asserts that no document was loaded or saved.</summary>
    public static void ShouldBeUntouched(this FakeDocumentStore store)
    {
        store.LastLoadedDocument.ShouldBeNull();
        store.SaveCount.ShouldBe(0);
    }

    /// <summary>Asserts one save that carried one audit entry of the operation.</summary>
    public static void ShouldHaveSavedOnce(this FakeDocumentStore store, DocumentLifecycleOperation operation)
    {
        store.AuditEntries.ShouldHaveSingleItem().Operation.ShouldBe(operation);
        store.SaveCount.ShouldBe(1);
    }
}
