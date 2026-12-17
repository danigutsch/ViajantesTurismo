using SharedKernel.DocumentWorkflow;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.Documents;

[TestFocus(TestFocus.CoreBehavior)]
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentRestoreReplayFinalizationTests
{
    private static readonly DateTimeOffset FinalizedAt = DocumentRestoreReplayTargetScenario.Now.AddHours(1);

    [Fact]
    public async Task RestoreFinalization_seals_a_restored_draft_that_renders_the_recorded_content()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var stored = await scenario.AddDraftRevision(ct);
        var draft = stored.Latest();
        var artifact = DocumentFinalizationReproduction.Render(stored, draft.Id, ct).ShouldNotBeNull().Content;
        var digest = DocumentArtifactDigest.ComputeSha256(artifact);
        var recorded = new DocumentFinalizationRecord(draft.Id, stored.Id, digest, FinalizedAt);

        // Act
        var outcome = await scenario.Target.RestoreFinalization(recorded, ct);
        var document = await scenario.SaveAndReadDocument(draft.Id, ct);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Applied);
        var restored = document.Lineage.Revisions.ShouldHaveSingleItem();
        restored.Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        restored.FinalizedAt.ShouldBe(FinalizedAt);
        restored.Artifact.ShouldNotBeNull().Sha256.ShouldBe(digest);
        restored.Artifact.ShouldNotBeNull().RendererVersion.ShouldBe(DocumentArtifactRendererVersion.Current);
        document.Lineage.HighestFinalizedRevision.ShouldBe(1);
        document.Lineage.RequiresRegeneration.ShouldBeFalse();
    }

    [Fact]
    public async Task RestoreFinalization_marks_the_lineage_and_finalizes_nothing_when_the_restored_draft_renders_other_content()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var stored = await scenario.AddDraftRevision(ct);
        var draft = stored.Latest();
        var otherDigest = DocumentArtifactDigest.ComputeSha256("content the source sealed"u8);
        var recorded = new DocumentFinalizationRecord(draft.Id, stored.Id, otherDigest, FinalizedAt);

        // Act
        var outcome = await scenario.Target.RestoreFinalization(recorded, ct);
        var document = await scenario.SaveAndReadDocument(draft.Id, ct);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        var restored = document.Lineage.Revisions.ShouldHaveSingleItem();
        restored.IsFinalized.ShouldBeFalse();
        restored.FinalizedAt.ShouldBeNull();
        document.Lineage.RegenerationRequiredRevisionId.ShouldBe(draft.Id);
        document.Lineage.HighestFinalizedRevision.ShouldBe(1);
    }

    [Fact]
    public async Task A_draft_removed_after_the_replay_finalized_an_older_revision_leaves_that_revision_finalized()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var stored = await scenario.AddRegeneratedRevision(ct);
        var (first, second) = (stored.Lineage.Revisions[0], stored.Latest());
        var artifact = DocumentFinalizationReproduction.Render(stored, first.Id, ct).ShouldNotBeNull().Content;
        var recorded = new DocumentFinalizationRecord(first.Id, stored.Id, DocumentArtifactDigest.ComputeSha256(artifact), FinalizedAt);
        var finalized = await scenario.Target.RestoreFinalization(recorded, ct);

        // Act
        var removed = await scenario.Target.RemoveDraftRevision(second.Id, ct);
        var document = await scenario.SaveAndReadDocument(first.Id, ct);

        // Assert
        (finalized, removed).ShouldBe((DocumentReplayOutcome.Applied, DocumentReplayOutcome.Applied));
        var restored = document.Lineage.Revisions.ShouldHaveSingleItem();
        (restored.Id, restored.Status).ShouldBe((first.Id, DocumentLifecycleStatus.Finalized));
        var keepsFacts = await scenario.HasRevision(second.Id, ct);
        keepsFacts.ShouldBeFalse();
    }

    [Fact]
    public async Task RestoreFinalization_reports_regeneration_for_a_lineage_the_restore_lacks()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var recorded = new DocumentFinalizationRecord(
            Guid.CreateVersion7(), Guid.CreateVersion7(), DocumentArtifactDigest.ComputeSha256("content the source sealed"u8), FinalizedAt);

        // Act
        var outcome = await scenario.Target.RestoreFinalization(recorded, TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.RegenerationRequired);
    }

    [Fact]
    public async Task RestoreFinalization_leaves_a_revision_the_restore_already_finalized_with_the_recorded_content()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var revisionId = await scenario.AddFinalizedRevision(ct);
        var lineageId = (await scenario.SaveAndReadDocument(revisionId, ct)).Id;
        var recorded = new DocumentFinalizationRecord(revisionId, lineageId, DocumentArtifactDigest.ComputeSha256("artifact"u8), FinalizedAt);

        // Act
        var outcome = await scenario.Target.RestoreFinalization(recorded, ct);
        var document = await scenario.SaveAndReadDocument(revisionId, ct);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        document.Lineage.Revisions.ShouldHaveSingleItem().FinalizedAt.ShouldBe(DocumentRestoreReplayTargetScenario.Now);
    }
}
