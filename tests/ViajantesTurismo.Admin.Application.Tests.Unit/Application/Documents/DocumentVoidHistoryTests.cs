using ViajantesTurismo.Admin.Testing.Builders;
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
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Finalize(revision.Id, "artifact"u8.ToArray(), now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var history = new FakeDocumentDispositionHistoryStore();
        var handler = new VoidDocumentCommandHandler(history, store, TimeProvider.System);

        // Act
        var result = await handler.Handle(
            new VoidDocumentCommand(revision.Id, DocumentVoidReason.AdministrativeVoid, DocumentAuditTestData.CreateContext()),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var entry = history.Entries.ShouldHaveSingleItem();
        entry.Kind.ShouldBe(DocumentDispositionKind.RevisionVoided);
        entry.TargetId.ShouldBe(revision.Id);
        entry.DocumentLineageId.ShouldBe(document.Id);
        entry.ReasonCode.ShouldBe("AdministrativeVoid");
        entry.OccurredAt.ShouldBe(revision.UpdatedAt);
        entry.ActorId.ShouldBeNull();
        entry.ContentSha256.ShouldBeNull();
    }

    [Fact]
    public async Task A_refused_void_records_nothing()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow());
        var revision = document.Latest();
        var store = new FakeDocumentStore();
        store.Add(document);
        var history = new FakeDocumentDispositionHistoryStore();
        var handler = new VoidDocumentCommandHandler(history, store, TimeProvider.System);

        // Act
        var result = await handler.Handle(
            new VoidDocumentCommand(revision.Id, DocumentVoidReason.AdministrativeVoid, DocumentAuditTestData.CreateContext()),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        history.Entries.ShouldBeEmpty();
    }

    [Fact]
    public void A_revision_that_is_not_voided_cannot_form_a_void_entry()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        Action record = () => DocumentDispositionHistoryRecords.Voided(document, document.Latest().Id);

        // Act
        var exception = record.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("A voided revision could not form its disposition history entry.");
    }
}
