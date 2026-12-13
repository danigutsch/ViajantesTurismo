using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[TestFocus(TestFocus.CoreBehavior)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentVoidHistoryTests
{
    [Fact]
    public async Task A_void_records_the_revision_its_lineage_the_reason_and_the_time()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var document = DocumentDraftTestData.Create(now);
        document.BeginReview(now).IsSuccess.ShouldBeTrue();
        document.Approve(now).IsSuccess.ShouldBeTrue();
        document.Finalize("artifact"u8.ToArray(), now, TestRenderer.Version).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var history = new FakeDocumentDispositionHistoryStore();
        var handler = new VoidDocumentCommandHandler(history, store, new FakeUnitOfWork(), TimeProvider.System);

        // Act
        var result = await handler.Handle(
            new VoidDocumentCommand(document.Id, DocumentVoidReason.AdministrativeVoid, DocumentAuditTestData.CreateContext()),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var entry = history.Entries.ShouldHaveSingleItem();
        entry.Kind.ShouldBe(DocumentDispositionKind.RevisionVoided);
        entry.TargetId.ShouldBe(document.Id);
        entry.DocumentLineageId.ShouldBe(document.DocumentLineageId);
        entry.ReasonCode.ShouldBe("AdministrativeVoid");
        entry.OccurredAt.UtcDateTime.ShouldBe(document.UpdatedAt);
        entry.ActorId.ShouldBeNull();
        entry.ContentSha256.ShouldBeNull();
    }

    [Fact]
    public async Task A_refused_void_records_nothing()
    {
        // Arrange
        var document = DocumentDraftTestData.Create(TimeProvider.System.GetUtcNow().UtcDateTime);
        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var history = new FakeDocumentDispositionHistoryStore();
        var handler = new VoidDocumentCommandHandler(history, store, new FakeUnitOfWork(), TimeProvider.System);

        // Act
        var result = await handler.Handle(
            new VoidDocumentCommand(document.Id, DocumentVoidReason.AdministrativeVoid, DocumentAuditTestData.CreateContext()),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        history.Entries.ShouldBeEmpty();
    }

    [Fact]
    public void A_revision_that_is_not_voided_cannot_form_a_void_entry()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var revisionId = lineage.Revisions.ShouldHaveSingleItem().Id;
        Action record = () => DocumentDispositionHistoryRecords.Voided(lineage, revisionId);

        // Act
        var exception = record.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("A voided revision could not form its disposition history entry.");
    }
}
