using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Test data for regenerated document revisions that need manual review.</summary>
internal static class DocumentManualReviewTestData
{
    /// <summary>Creates a store holding a regenerated revision under review whose source changed while the template stays current.</summary>
    public static (FakeDocumentStore Store, TravelDocument Document, DocumentRevision Revision) CreateStoreWithChangedRevision()
    {
        var now = new DateTimeOffset(2026, 7, 20, 0, 0, 0, TimeSpan.Zero);
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Regenerated(
            document.Latest().Id, now, TravelDocumentBuilder.Draft(document.Lineage.SourceId, sourceVersion: "SOURCE-VERSION-2"));
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        return (store, document, revision);
    }
}
