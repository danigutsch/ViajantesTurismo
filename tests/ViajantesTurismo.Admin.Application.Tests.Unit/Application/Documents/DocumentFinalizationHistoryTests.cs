using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[TestFocus(TestFocus.CoreBehavior)]
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentFinalizationHistoryTests
{
    private static readonly DateTimeOffset BackupPoint = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Finalization_records_the_revision_its_lineage_and_the_digest_of_the_sealed_artifact()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var document = DocumentDraftTestData.Create(now);
        document.BeginReview(now).IsSuccess.ShouldBeTrue();
        document.Approve(now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var history = new FakeDocumentDispositionHistoryStore();
        var handler = new FinalizeDocumentCommandHandler(history, store, new FakeUnitOfWork(), TimeProvider.System, new FakeDocumentSourceVersionReader());

        // Act
        var result = await handler.Handle(
            new FinalizeDocumentCommand(document.Id, DocumentAuditTestData.CreateContext()), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var entry = history.Entries.ShouldHaveSingleItem();
        entry.Kind.ShouldBe(DocumentDispositionKind.RevisionFinalized);
        entry.TargetId.ShouldBe(document.Id);
        entry.DocumentLineageId.ShouldBe(document.DocumentLineageId);
        entry.ContentSha256.ShouldBe(document.FinalizedArtifactSha256);
        entry.ReasonCode.ShouldBe(DocumentDispositionEntry.FinalizationReasonCode);
        entry.OccurredAt.UtcDateTime.ShouldBe(document.FinalizedAt.ShouldNotBeNull());
        entry.ActorId.ShouldBeNull();
    }

    [Fact]
    public async Task A_refused_finalization_records_nothing()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var document = DocumentDraftTestData.Create(now);
        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var history = new FakeDocumentDispositionHistoryStore();
        var handler = new FinalizeDocumentCommandHandler(history, store, new FakeUnitOfWork(), TimeProvider.System, new FakeDocumentSourceVersionReader());

        // Act
        var result = await handler.Handle(
            new FinalizeDocumentCommand(document.Id, DocumentAuditTestData.CreateContext()), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        history.Entries.ShouldBeEmpty();
    }

    [Fact]
    public void A_revision_that_is_not_finalized_cannot_form_a_finalization_entry()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var revisionId = lineage.Revisions.ShouldHaveSingleItem().Id;
        Action record = () => DocumentDispositionHistoryRecords.Finalized(lineage, revisionId);

        // Act
        var exception = record.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("A finalized revision could not form its disposition history entry.");
    }

    [Fact]
    public async Task Replay_counts_a_finalization_the_restore_cannot_reproduce_and_copies_its_entry()
    {
        // Arrange
        var restored = new FakeDocumentDispositionHistoryStore();
        var target = new RecordingDocumentReplayTarget { Outcome = DocumentReplayOutcome.RegenerationRequired };
        var unitOfWork = new FakeUnitOfWork();
        var finalized = DocumentDispositionEntry.RevisionFinalized(new DocumentFinalizationRecord(
            Guid.CreateVersion7(), Guid.CreateVersion7(), new string('a', DocumentDispositionLimits.ContentSha256Length), BackupPoint.AddMinutes(1))).Value;
        var watermark = DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1));
        var command = new ReplayDocumentDispositionHistoryCommand(BackupPoint, DocumentDispositionTestData.Snapshot(BackupPoint, watermark, finalized));
        var handler = new ReplayDocumentDispositionHistoryCommandHandler(restored, target, unitOfWork);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Value.ShouldBe(new DocumentRestoreReplayReport(0, 0, 0, 0, watermark.CompleteThrough) { RegenerationRequired = 1 });
        restored.Entries.ShouldBe([finalized]);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public void Reproduction_renders_a_contract_draft_exactly_as_finalization_does()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var draft = DocumentDraftTestData.Create(TimeProvider.System.GetUtcNow().UtcDateTime);

        // Act
        var reproduced = DocumentFinalizationReproduction.Render(draft, DocumentTemplates.Registry, ct);

        // Assert
        var artifact = reproduced.ShouldNotBeNull();
        artifact.Content.ShouldBe(DocumentArtifactRenderer.Render(draft, ct).Value);
        artifact.RendererVersion.ShouldBe(DocumentArtifactRendererVersion.Current);
    }

    [Fact]
    public void Reproduction_renders_nothing_for_a_payment_instruction_or_an_unregistered_template_version()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var paymentInstruction = DocumentDraftTestData.Create(now, type: DocumentType.PaymentInstructions);
        var unregistered = DocumentDraftTestData.Create(now, templateVersion: "999");

        // Act
        var encrypted = DocumentFinalizationReproduction.Render(paymentInstruction, DocumentTemplates.Registry, ct);
        var unknownTemplate = DocumentFinalizationReproduction.Render(unregistered, DocumentTemplates.Registry, ct);

        // Assert
        encrypted.ShouldBeNull();
        unknownTemplate.ShouldBeNull();
    }
}
