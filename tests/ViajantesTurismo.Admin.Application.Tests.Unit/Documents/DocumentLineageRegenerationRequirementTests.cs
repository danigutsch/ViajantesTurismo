using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[TestFocus(TestFocus.CoreBehavior)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentLineageRegenerationRequirementTests
{
    [Fact]
    public void A_lineage_that_no_restore_marked_requires_no_regeneration()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var revision = lineage.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(lineage, revision.Id, DocumentFinalizationTestData.Artifact);

        // Act
        var required = lineage.RequiresRegenerationOf(revision);

        // Assert
        required.ShouldBeFalse();
    }

    [Fact]
    public void The_revision_whose_finalization_a_restore_lost_and_every_older_revision_require_regeneration()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var first = lineage.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(lineage, first.Id, "older artifact"u8.ToArray());
        var second = DocumentFinalizationTestData.AddRevision(lineage, first.Id);
        var recorded = DocumentFinalizationTestData.Recorded(lineage, second.Id, DocumentFinalizationTestData.Artifact);
        lineage.RestoreFinalization(recorded, new RenderedDocumentArtifact("edited content"u8.ToArray(), TestRenderer.Version)).ShouldBe(DocumentReplayOutcome.RegenerationRequired);

        // Act
        var marked = lineage.RequiresRegenerationOf(second);
        var older = lineage.RequiresRegenerationOf(first);

        // Assert
        marked.ShouldBeTrue();
        older.ShouldBeTrue();
    }

    [Fact]
    public void A_revision_regenerated_after_the_mark_requires_no_regeneration_and_finalizing_it_lifts_the_requirement()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var lost = lineage.Revisions.ShouldHaveSingleItem();
        var recorded = DocumentFinalizationTestData.Recorded(lineage, lost.Id, DocumentFinalizationTestData.Artifact);
        lineage.RestoreFinalization(recorded, new RenderedDocumentArtifact("edited content"u8.ToArray(), TestRenderer.Version)).ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        var regenerated = DocumentFinalizationTestData.AddRevision(lineage, lost.Id);

        // Act
        var regeneratedBefore = lineage.RequiresRegenerationOf(regenerated);
        var lostBefore = lineage.RequiresRegenerationOf(lost);
        DocumentFinalizationTestData.Finalize(lineage, regenerated.Id, "regenerated artifact"u8.ToArray());
        var lostAfter = lineage.RequiresRegenerationOf(lost);
        var regeneratedAfter = lineage.RequiresRegenerationOf(regenerated);

        // Assert
        regeneratedBefore.ShouldBeFalse();
        lostBefore.ShouldBeTrue();
        lostAfter.ShouldBeFalse();
        regeneratedAfter.ShouldBeFalse();
    }

    [Fact]
    public void A_superseded_revision_requires_regeneration_when_the_restore_lacks_the_revision_that_replaced_it()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var held = lineage.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(lineage, held.Id, "older artifact"u8.ToArray());
        var recorded = DocumentFinalizationTestData.Recorded(lineage, Guid.CreateVersion7(), DocumentFinalizationTestData.Artifact);
        lineage.RestoreFinalization(recorded, rendered: null).ShouldBe(DocumentReplayOutcome.RegenerationRequired);

        // Act
        var required = lineage.RequiresRegenerationOf(held);

        // Assert
        held.Status.ShouldBe(DocumentStatus.Superseded);
        required.ShouldBeTrue();
    }

    [Fact]
    public void An_older_draft_cannot_be_finalized_and_requires_regeneration_when_the_restore_lacks_the_lost_revision()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var finalized = lineage.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(lineage, finalized.Id, "older artifact"u8.ToArray());
        var olderDraft = DocumentFinalizationTestData.AddRevision(lineage, finalized.Id);
        var now = DocumentFinalizationTestData.FinalizedAt.UtcDateTime.AddDays(1);
        var context = DocumentAuditTestData.CreateContext();
        lineage.BeginReview(olderDraft.Id, now, context).IsSuccess.ShouldBeTrue();
        lineage.Approve(olderDraft.Id, now, context).IsSuccess.ShouldBeTrue();
        var recorded = DocumentFinalizationTestData.Recorded(lineage, Guid.CreateVersion7(), DocumentFinalizationTestData.Artifact);
        lineage.RestoreFinalization(recorded, rendered: null).ShouldBe(DocumentReplayOutcome.RegenerationRequired);

        // Act
        var required = lineage.RequiresRegenerationOf(olderDraft);
        var finalization = lineage.Finalize(olderDraft.Id, "other content"u8.ToArray(), now, context, TestRenderer.Version);
        var regenerated = DocumentFinalizationTestData.AddRevision(lineage, olderDraft.Id);
        var regeneratedRequired = lineage.RequiresRegenerationOf(regenerated);
        DocumentFinalizationTestData.Finalize(lineage, regenerated.Id, "regenerated artifact"u8.ToArray());

        // Assert
        required.ShouldBeTrue();
        finalization.Status.ShouldBe(ResultStatus.Conflict);
        olderDraft.IsFinalized.ShouldBeFalse();
        finalized.Status.ShouldBe(DocumentStatus.Superseded);
        regeneratedRequired.ShouldBeFalse();
        regenerated.IsFinalized.ShouldBeTrue();
        lineage.RequiresRegeneration.ShouldBeFalse();
    }

    [Fact]
    public void A_revision_of_another_lineage_requires_no_regeneration()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var lost = lineage.Revisions.ShouldHaveSingleItem();
        var recorded = DocumentFinalizationTestData.Recorded(lineage, lost.Id, DocumentFinalizationTestData.Artifact);
        lineage.RestoreFinalization(recorded, new RenderedDocumentArtifact("edited content"u8.ToArray(), TestRenderer.Version)).ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        var foreign = DocumentLineageTestData.Create().Revisions.ShouldHaveSingleItem();

        // Act
        var required = lineage.RequiresRegenerationOf(foreign);

        // Assert
        required.ShouldBeFalse();
    }
}
