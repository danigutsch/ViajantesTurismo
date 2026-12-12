using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;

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
        var draft = await scenario.AddDraftRevision(ct);
        var artifact = DocumentArtifactRenderer.Render(draft, ct).Value;
        var digest = DocumentArtifactBody.ComputeSha256(artifact);
        var recorded = new DocumentFinalizationRecord(draft.Id, draft.DocumentLineageId, digest, FinalizedAt);

        // Act
        var outcome = await scenario.Target.RestoreFinalization(recorded, ct);
        var lineage = await scenario.SaveAndReadLineage(draft.Id, ct);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Applied);
        var restored = lineage.Revisions.ShouldHaveSingleItem();
        restored.Status.ShouldBe(DocumentStatus.Finalized);
        restored.FinalizedAt.ShouldBe(FinalizedAt.UtcDateTime);
        restored.FinalizedArtifactSha256.ShouldBe(digest);
        restored.FinalizedArtifactRendererVersion.ShouldBe(DocumentArtifactRendererVersion.Current);
        lineage.HighestFinalizedRevision.ShouldBe(1);
        lineage.RequiresRegeneration.ShouldBeFalse();
    }

    [Fact]
    public async Task RestoreFinalization_marks_the_lineage_and_finalizes_nothing_when_the_restored_draft_renders_other_content()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var draft = await scenario.AddDraftRevision(ct);
        var otherDigest = DocumentArtifactBody.ComputeSha256("content the source sealed"u8);
        var recorded = new DocumentFinalizationRecord(draft.Id, draft.DocumentLineageId, otherDigest, FinalizedAt);

        // Act
        var outcome = await scenario.Target.RestoreFinalization(recorded, ct);
        var lineage = await scenario.SaveAndReadLineage(draft.Id, ct);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        var restored = lineage.Revisions.ShouldHaveSingleItem();
        restored.IsFinalized.ShouldBeFalse();
        restored.FinalizedAt.ShouldBeNull();
        lineage.RegenerationRequiredRevisionId.ShouldBe(draft.Id);
        lineage.HighestFinalizedRevision.ShouldBe(1);
    }

    [Fact]
    public async Task RestoreFinalization_reports_regeneration_for_a_lineage_the_restore_lacks()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var recorded = new DocumentFinalizationRecord(
            Guid.CreateVersion7(), Guid.CreateVersion7(), DocumentArtifactBody.ComputeSha256("content the source sealed"u8), FinalizedAt);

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
        var lineageId = (await scenario.SaveAndReadLineage(revisionId, ct)).Id;
        var recorded = new DocumentFinalizationRecord(revisionId, lineageId, DocumentArtifactBody.ComputeSha256("artifact"u8), FinalizedAt);

        // Act
        var outcome = await scenario.Target.RestoreFinalization(recorded, ct);
        var lineage = await scenario.SaveAndReadLineage(revisionId, ct);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        lineage.Revisions.ShouldHaveSingleItem().FinalizedAt.ShouldBe(DocumentRestoreReplayTargetScenario.Now.UtcDateTime);
    }
}
