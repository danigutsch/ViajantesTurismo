using ViajantesTurismo.Admin.Testing.Builders;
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
        var scenario = DocumentRevisionScenario.Approved();

        // Act
        var result = await scenario.FinalizeHandler.Handle(
            new FinalizeDocumentCommand(scenario.Revision.Id, DocumentAuditTestData.CreateContext()), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var entry = scenario.History.Entries.ShouldHaveSingleItem();
        entry.Kind.ShouldBe(DocumentDispositionKind.RevisionFinalized);
        entry.TargetId.ShouldBe(scenario.Revision.Id);
        entry.DocumentLineageId.ShouldBe(scenario.Document.Id);
        entry.ContentSha256.ShouldBe(scenario.Revision.Artifact.ShouldNotBeNull().Sha256);
        entry.ReasonCode.ShouldBe(DocumentDispositionEntry.FinalizationReasonCode);
        entry.OccurredAt.ShouldBe(scenario.Revision.FinalizedAt.ShouldNotBeNull());
        entry.ActorId.ShouldBeNull();
    }

    [Fact]
    public async Task A_refused_finalization_records_nothing()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.Draft();

        // Act
        var result = await scenario.FinalizeHandler.Handle(
            new FinalizeDocumentCommand(scenario.Revision.Id, DocumentAuditTestData.CreateContext()), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.History.Entries.ShouldBeEmpty();
    }

    [Fact]
    public void A_revision_that_is_not_finalized_cannot_form_a_finalization_entry()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        Action record = () => DocumentDispositionHistoryRecords.Finalized(document, document.Latest().Id);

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
        var draft = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow());

        // Act
        var reproduced = DocumentFinalizationReproduction.Render(draft, draft.Latest().Id, ct);

        // Assert
        var artifact = reproduced.ShouldNotBeNull();
        artifact.Content.ShouldBe(DocumentArtifactRenderer.Render(draft.Latest().Content, ct).Value.Content);
        artifact.RendererVersion.ShouldBe(DocumentArtifactRendererVersion.Current);
    }

    [Fact]
    public void Reproduction_renders_nothing_for_a_payment_instruction_or_an_absent_revision()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var paymentInstruction = TravelDocumentBuilder.Create(type: DocumentType.PaymentInstructions);
        var contract = TravelDocumentBuilder.Create();

        // Act
        var encrypted = DocumentFinalizationReproduction.Render(paymentInstruction, paymentInstruction.Latest().Id, ct);
        var absent = DocumentFinalizationReproduction.Render(contract, Guid.CreateVersion7(), ct);

        // Assert
        encrypted.ShouldBeNull();
        absent.ShouldBeNull();
    }
}
