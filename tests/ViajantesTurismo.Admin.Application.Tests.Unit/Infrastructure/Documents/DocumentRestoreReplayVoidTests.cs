using SharedKernel.DocumentWorkflow;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.Documents;

[TestFocus(TestFocus.CoreBehavior)]
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentRestoreReplayVoidTests
{
    private static readonly DateTimeOffset FinalizedAt = DocumentRestoreReplayTargetScenario.Now.AddHours(1);
    private static readonly DateTimeOffset VoidedAt = DocumentRestoreReplayTargetScenario.Now.AddHours(2);

    [Fact]
    public async Task RestoreVoid_voids_a_revision_the_restore_holds_finalized()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var revisionId = await scenario.AddFinalizedRevision(ct);
        var lineageId = (await scenario.SaveAndReadDocument(revisionId, ct)).Id;
        var recorded = new DocumentVoidRecord(revisionId, lineageId, DocumentVoidReason.AdministrativeVoid, VoidedAt);

        // Act
        var outcome = await scenario.Target.RestoreVoid(recorded, ct);
        var document = await scenario.SaveAndReadDocument(revisionId, ct);
        var repeated = await scenario.Target.RestoreVoid(recorded, ct);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Applied);
        repeated.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        var restored = document.Lineage.Revisions.ShouldHaveSingleItem();
        restored.Status.ShouldBe(DocumentLifecycleStatus.Voided);
        restored.VoidReason.ShouldBe(nameof(DocumentVoidReason.AdministrativeVoid));
        restored.UpdatedAt.ShouldBe(VoidedAt);
        restored.FinalizedAt.ShouldBe(DocumentRestoreReplayTargetScenario.Now);
    }

    [Fact]
    public async Task RestoreVoid_voids_a_revision_that_the_same_replay_finalized_before()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var stored = await scenario.AddDraftRevision(ct);
        var draft = stored.Latest();
        var digest = DocumentArtifactDigest.ComputeSha256(DocumentFinalizationReproduction.Render(stored, draft.Id, ct).ShouldNotBeNull().Content);
        var finalization = new DocumentFinalizationRecord(draft.Id, stored.Id, digest, FinalizedAt);
        var recorded = new DocumentVoidRecord(draft.Id, stored.Id, DocumentVoidReason.ApprovalWithdrawn, VoidedAt);

        // Act
        var finalized = await scenario.Target.RestoreFinalization(finalization, ct);
        var outcome = await scenario.Target.RestoreVoid(recorded, ct);
        var document = await scenario.SaveAndReadDocument(draft.Id, ct);

        // Assert
        finalized.ShouldBe(DocumentReplayOutcome.Applied);
        outcome.ShouldBe(DocumentReplayOutcome.Applied);
        var restored = document.Lineage.Revisions.ShouldHaveSingleItem();
        restored.Status.ShouldBe(DocumentLifecycleStatus.Voided);
        restored.VoidReason.ShouldBe(nameof(DocumentVoidReason.ApprovalWithdrawn));
        restored.FinalizedAt.ShouldBe(FinalizedAt);
        restored.Artifact.ShouldNotBeNull().Sha256.ShouldBe(digest);
        document.Lineage.RequiresRegeneration.ShouldBeFalse();
    }

    [Fact]
    public async Task RestoreVoid_leaves_a_revision_whose_finalization_the_same_replay_could_not_reproduce()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var stored = await scenario.AddDraftRevision(ct);
        var draft = stored.Latest();
        var otherDigest = DocumentArtifactDigest.ComputeSha256("content the source sealed"u8);
        var finalization = new DocumentFinalizationRecord(draft.Id, stored.Id, otherDigest, FinalizedAt);
        var recorded = new DocumentVoidRecord(draft.Id, stored.Id, DocumentVoidReason.AdministrativeVoid, VoidedAt);

        // Act
        var finalized = await scenario.Target.RestoreFinalization(finalization, ct);
        var outcome = await scenario.Target.RestoreVoid(recorded, ct);
        var document = await scenario.SaveAndReadDocument(draft.Id, ct);

        // Assert
        finalized.ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        outcome.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        document.Lineage.Revisions.ShouldHaveSingleItem().IsFinalized.ShouldBeFalse();
        document.Lineage.RegenerationRequiredRevisionId.ShouldBe(draft.Id);
    }

    [Fact]
    public async Task RestoreVoid_refuses_a_revision_the_restore_never_finalized()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var stored = await scenario.AddDraftRevision(ct);
        var draft = stored.Latest();
        var recorded = new DocumentVoidRecord(draft.Id, stored.Id, DocumentVoidReason.AdministrativeVoid, VoidedAt);

        // Act
        var outcome = await scenario.Target.RestoreVoid(recorded, ct);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Missing);
    }

    [Fact]
    public async Task RestoreVoid_changes_nothing_for_a_lineage_the_restore_lacks()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var recorded = new DocumentVoidRecord(Guid.CreateVersion7(), Guid.CreateVersion7(), DocumentVoidReason.AdministrativeVoid, VoidedAt);

        // Act
        var outcome = await scenario.Target.RestoreVoid(recorded, TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
    }
}
