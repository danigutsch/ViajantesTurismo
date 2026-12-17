using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[TestFocus(TestFocus.CoreBehavior)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class TravelDocumentFinalizationRestoreTests
{
    [Fact]
    public void A_restored_draft_that_renders_the_recorded_content_is_sealed_with_the_recorded_time_and_supersedes_the_older_artifact()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var first = document.Lineage.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(document, first.Id, "older artifact"u8.ToArray());
        var second = DocumentFinalizationTestData.AddRevision(document, first.Id);
        var artifact = DocumentFinalizationTestData.Artifact;
        var recorded = DocumentFinalizationTestData.Recorded(document, second.Id, artifact);

        // Act
        var outcome = document.RestoreFinalization(recorded, new RenderedDocumentArtifact(artifact, TestRenderer.Version));

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Applied);
        second.Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        second.FinalizedAt.ShouldBe(DocumentFinalizationTestData.FinalizedAt);
        second.Artifact.ShouldNotBeNull().Sha256.ShouldBe(recorded.ContentSha256);
        second.Artifact.ShouldNotBeNull().RendererVersion.ShouldBe(TestRenderer.Version);
        document.GetFacts(second.Id).ShouldNotBeNull().CopyArtifactContent().ShouldNotBeNull().ToArray().ShouldBe(artifact);
        first.Status.ShouldBe(DocumentLifecycleStatus.Superseded);
        document.Lineage.HighestFinalizedRevision.ShouldBe(2);
        document.Lineage.RequiresRegeneration.ShouldBeFalse();
        document.Lineage.PendingAuditEntries.ShouldBeEmpty();
    }

    [Fact]
    public void A_restored_draft_with_other_content_stays_unfinalized_and_can_no_longer_be_finalized()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Lineage.Revisions.ShouldHaveSingleItem();
        var recorded = DocumentFinalizationTestData.Recorded(document, revision.Id, DocumentFinalizationTestData.Artifact);
        var now = DocumentFinalizationTestData.FinalizedAt.AddDays(1);

        // Act
        var outcome = document.RestoreFinalization(recorded, new RenderedDocumentArtifact("edited content"u8.ToArray(), TestRenderer.Version));
        var review = document.BeginReview(revision.Id, now);
        var approval = document.Approve(revision.Id, now);
        var check = document.Lineage.CheckSealable(revision.Id);
        var finalization = document.Finalize(revision.Id, "edited content"u8.ToArray(), now);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        review.IsSuccess.ShouldBeTrue();
        approval.IsSuccess.ShouldBeTrue();
        check.Status.ShouldBe(ResultStatus.Conflict);
        finalization.Status.ShouldBe(ResultStatus.Conflict);
        revision.FinalizedAt.ShouldBeNull();
        revision.IsFinalized.ShouldBeFalse();
        document.Lineage.RequiresRegeneration.ShouldBeTrue();
        document.Lineage.RegenerationRequiredRevisionId.ShouldBe(revision.Id);
        document.Lineage.HighestFinalizedRevision.ShouldBe(1);
    }

    [Fact]
    public void A_restored_draft_that_cannot_be_rendered_requires_regeneration()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Lineage.Revisions.ShouldHaveSingleItem();
        var recorded = DocumentFinalizationTestData.Recorded(document, revision.Id, DocumentFinalizationTestData.Artifact);

        // Act
        var outcome = document.RestoreFinalization(recorded, artifact: null);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        revision.FinalizedAt.ShouldBeNull();
        document.Lineage.RegenerationRequiredRevisionId.ShouldBe(revision.Id);
    }

    [Fact]
    public void A_finalized_revision_the_restore_lacks_marks_the_lineage_once()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var lostRevisionId = Guid.CreateVersion7();
        var recorded = DocumentFinalizationTestData.Recorded(document, lostRevisionId, DocumentFinalizationTestData.Artifact);

        // Act
        var first = document.RestoreFinalization(recorded, artifact: null);
        var repeated = document.RestoreFinalization(recorded, artifact: null);

        // Assert
        first.ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        repeated.ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        document.Lineage.RegenerationRequiredRevisionId.ShouldBe(lostRevisionId);
        document.Lineage.HighestFinalizedRevision.ShouldBe(document.Lineage.HighestRevision);
    }

    [Fact]
    public void A_lost_finalization_supersedes_the_older_artifact_whether_the_restore_holds_the_lost_revision_or_not()
    {
        // Arrange
        var held = TravelDocumentBuilder.Create();
        var heldFirst = held.Lineage.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(held, heldFirst.Id, "older artifact"u8.ToArray());
        var heldSecond = DocumentFinalizationTestData.AddRevision(held, heldFirst.Id);
        var lacking = TravelDocumentBuilder.Create();
        var lackingFirst = lacking.Lineage.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(lacking, lackingFirst.Id, "older artifact"u8.ToArray());
        var artifact = DocumentFinalizationTestData.Artifact;

        // Act
        var heldOutcome = held.RestoreFinalization(
            DocumentFinalizationTestData.Recorded(held, heldSecond.Id, artifact), new RenderedDocumentArtifact("edited content"u8.ToArray(), TestRenderer.Version));
        var lackingOutcome = lacking.RestoreFinalization(
            DocumentFinalizationTestData.Recorded(lacking, Guid.CreateVersion7(), artifact), artifact: null);

        // Assert
        heldOutcome.ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        lackingOutcome.ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        heldFirst.Status.ShouldBe(DocumentLifecycleStatus.Superseded);
        heldSecond.IsFinalized.ShouldBeFalse();
        held.Lineage.HighestFinalizedRevision.ShouldBe(2);
        lackingFirst.Status.ShouldBe(DocumentLifecycleStatus.Superseded);
        lackingFirst.IsFinalized.ShouldBeFalse();
        lacking.Lineage.HighestFinalizedRevision.ShouldBe(1);
    }

    [Fact]
    public void A_revision_the_restore_already_finalized_is_left_alone_when_it_holds_the_recorded_content_and_contradicts_the_history_otherwise()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Lineage.Revisions.ShouldHaveSingleItem();
        var artifact = DocumentFinalizationTestData.Artifact;
        DocumentFinalizationTestData.Finalize(document, revision.Id, artifact);
        var finalizedAt = revision.FinalizedAt;

        // Act
        var same = document.RestoreFinalization(DocumentFinalizationTestData.Recorded(document, revision.Id, artifact), new RenderedDocumentArtifact(artifact, TestRenderer.Version));
        var other = document.RestoreFinalization(
            DocumentFinalizationTestData.Recorded(document, revision.Id, "other artifact"u8.ToArray()), new RenderedDocumentArtifact(artifact, TestRenderer.Version));

        // Assert
        same.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        other.ShouldBe(DocumentReplayOutcome.Missing);
        revision.FinalizedAt.ShouldBe(finalizedAt);
        document.Lineage.RequiresRegeneration.ShouldBeFalse();
    }

    [Fact]
    public void A_recorded_finalization_older_than_a_revision_the_restore_finalized_contradicts_the_history()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var first = document.Lineage.Revisions.ShouldHaveSingleItem();
        var second = DocumentFinalizationTestData.AddRevision(document, first.Id);
        DocumentFinalizationTestData.Finalize(document, second.Id, "newer artifact"u8.ToArray());
        var artifact = DocumentFinalizationTestData.Artifact;

        // Act
        var outcome = document.RestoreFinalization(DocumentFinalizationTestData.Recorded(document, first.Id, artifact), new RenderedDocumentArtifact(artifact, TestRenderer.Version));

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Missing);
        first.FinalizedAt.ShouldBeNull();
        second.Status.ShouldBe(DocumentLifecycleStatus.Finalized);
    }

    [Fact]
    public void An_empty_rendered_artifact_is_never_sealed_even_when_its_digest_is_the_recorded_one()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Lineage.Revisions.ShouldHaveSingleItem();
        byte[] empty = [];

        // Act
        var outcome = document.RestoreFinalization(DocumentFinalizationTestData.Recorded(document, revision.Id, empty), new RenderedDocumentArtifact(empty, TestRenderer.Version));

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Missing);
        revision.FinalizedAt.ShouldBeNull();
    }

    [Fact]
    public void A_regenerated_revision_can_be_finalized_and_clears_the_regeneration_mark()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var lost = document.Lineage.Revisions.ShouldHaveSingleItem();
        var recorded = DocumentFinalizationTestData.Recorded(document, lost.Id, DocumentFinalizationTestData.Artifact);
        document.RestoreFinalization(recorded, artifact: null).ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        var regenerated = DocumentFinalizationTestData.AddRevision(document, lost.Id);

        // Act
        DocumentFinalizationTestData.Finalize(document, regenerated.Id, "regenerated artifact"u8.ToArray());

        // Assert
        regenerated.Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        lost.IsFinalized.ShouldBeFalse();
        document.Lineage.RequiresRegeneration.ShouldBeFalse();
        document.Lineage.RegenerationRequiredRevisionId.ShouldBeNull();
        document.Lineage.HighestFinalizedRevision.ShouldBe(2);
    }

    [Fact]
    public void DescribeFinalization_names_the_revision_the_lineage_the_digest_and_a_fixed_reason_code_only()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Lineage.Revisions.ShouldHaveSingleItem();
        var artifact = DocumentFinalizationTestData.Artifact;
        DocumentFinalizationTestData.Finalize(document, revision.Id, artifact);

        // Act
        var described = document.DescribeFinalization(revision.Id);

        // Assert
        described.IsSuccess.ShouldBeTrue();
        var entry = described.Value;
        entry.Kind.ShouldBe(DocumentDispositionKind.RevisionFinalized);
        entry.TargetId.ShouldBe(revision.Id);
        entry.DocumentLineageId.ShouldBe(document.Id);
        entry.ContentSha256.ShouldBe(DocumentArtifactDigest.ComputeSha256(artifact));
        entry.ReasonCode.ShouldBe(DocumentDispositionEntry.FinalizationReasonCode);
        entry.OccurredAt.ShouldBe(revision.FinalizedAt.ShouldNotBeNull());
        entry.ActorId.ShouldBeNull();
        entry.PurposeCode.ShouldBeNull();
        entry.AuthorityReference.ShouldBeNull();
    }

    [Fact]
    public void DescribeFinalization_refuses_an_unfinalized_and_an_absent_revision()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Lineage.Revisions.ShouldHaveSingleItem();

        // Act
        var unfinalized = document.DescribeFinalization(revision.Id);
        var absent = document.DescribeFinalization(Guid.CreateVersion7());

        // Assert
        unfinalized.ShouldBe(DocumentDispositionHistoryErrors.InvalidEntry().ConvertError<DocumentDispositionEntry>());
        absent.ShouldBe(DocumentDispositionHistoryErrors.InvalidEntry().ConvertError<DocumentDispositionEntry>());
    }

    [Fact]
    public void A_lineage_that_no_restore_marked_requires_no_regeneration()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Lineage.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(document, revision.Id, DocumentFinalizationTestData.Artifact);

        // Act
        var required = document.Lineage.RequiresRegenerationOf(revision);

        // Assert
        required.ShouldBeFalse();
    }

    [Fact]
    public void The_revision_whose_finalization_a_restore_lost_and_every_older_revision_require_regeneration()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var first = document.Lineage.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(document, first.Id, "older artifact"u8.ToArray());
        var second = DocumentFinalizationTestData.AddRevision(document, first.Id);
        var recorded = DocumentFinalizationTestData.Recorded(document, second.Id, DocumentFinalizationTestData.Artifact);
        document.RestoreFinalization(recorded, new RenderedDocumentArtifact("edited content"u8.ToArray(), TestRenderer.Version)).ShouldBe(DocumentReplayOutcome.RegenerationRequired);

        // Act
        var marked = document.Lineage.RequiresRegenerationOf(second);
        var older = document.Lineage.RequiresRegenerationOf(first);

        // Assert
        marked.ShouldBeTrue();
        older.ShouldBeTrue();
    }

    [Fact]
    public void A_revision_regenerated_after_the_mark_requires_no_regeneration_and_finalizing_it_lifts_the_requirement()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var lost = document.Lineage.Revisions.ShouldHaveSingleItem();
        var recorded = DocumentFinalizationTestData.Recorded(document, lost.Id, DocumentFinalizationTestData.Artifact);
        document.RestoreFinalization(recorded, new RenderedDocumentArtifact("edited content"u8.ToArray(), TestRenderer.Version)).ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        var regenerated = DocumentFinalizationTestData.AddRevision(document, lost.Id);

        // Act
        var regeneratedBefore = document.Lineage.RequiresRegenerationOf(regenerated);
        var lostBefore = document.Lineage.RequiresRegenerationOf(lost);
        DocumentFinalizationTestData.Finalize(document, regenerated.Id, "regenerated artifact"u8.ToArray());
        var lostAfter = document.Lineage.RequiresRegenerationOf(lost);
        var regeneratedAfter = document.Lineage.RequiresRegenerationOf(regenerated);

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
        var document = TravelDocumentBuilder.Create();
        var held = document.Lineage.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(document, held.Id, "older artifact"u8.ToArray());
        var recorded = DocumentFinalizationTestData.Recorded(document, Guid.CreateVersion7(), DocumentFinalizationTestData.Artifact);
        document.RestoreFinalization(recorded, artifact: null).ShouldBe(DocumentReplayOutcome.RegenerationRequired);

        // Act
        var required = document.Lineage.RequiresRegenerationOf(held);

        // Assert
        held.Status.ShouldBe(DocumentLifecycleStatus.Superseded);
        required.ShouldBeTrue();
    }

    [Fact]
    public void An_older_draft_cannot_be_finalized_and_requires_regeneration_when_the_restore_lacks_the_lost_revision()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var finalized = document.Lineage.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(document, finalized.Id, "older artifact"u8.ToArray());
        var olderDraft = DocumentFinalizationTestData.AddRevision(document, finalized.Id);
        var now = DocumentFinalizationTestData.FinalizedAt.AddDays(1);
        document.Approved(olderDraft.Id, now);
        var recorded = DocumentFinalizationTestData.Recorded(document, Guid.CreateVersion7(), DocumentFinalizationTestData.Artifact);
        document.RestoreFinalization(recorded, artifact: null).ShouldBe(DocumentReplayOutcome.RegenerationRequired);

        // Act
        var required = document.Lineage.RequiresRegenerationOf(olderDraft);
        var finalization = document.Finalize(olderDraft.Id, "other content"u8.ToArray(), now);
        var regenerated = DocumentFinalizationTestData.AddRevision(document, olderDraft.Id);
        var regeneratedRequired = document.Lineage.RequiresRegenerationOf(regenerated);
        DocumentFinalizationTestData.Finalize(document, regenerated.Id, "regenerated artifact"u8.ToArray());

        // Assert
        required.ShouldBeTrue();
        finalization.Status.ShouldBe(ResultStatus.Conflict);
        olderDraft.IsFinalized.ShouldBeFalse();
        finalized.Status.ShouldBe(DocumentLifecycleStatus.Superseded);
        regeneratedRequired.ShouldBeFalse();
        regenerated.IsFinalized.ShouldBeTrue();
        document.Lineage.RequiresRegeneration.ShouldBeFalse();
    }

    [Fact]
    public void A_revision_of_another_lineage_requires_no_regeneration()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var lost = document.Lineage.Revisions.ShouldHaveSingleItem();
        var recorded = DocumentFinalizationTestData.Recorded(document, lost.Id, DocumentFinalizationTestData.Artifact);
        document.RestoreFinalization(recorded, new RenderedDocumentArtifact("edited content"u8.ToArray(), TestRenderer.Version)).ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        var foreign = TravelDocumentBuilder.Create().Latest();

        // Act
        var required = document.Lineage.RequiresRegenerationOf(foreign);

        // Assert
        required.ShouldBeFalse();
    }

    [Fact]
    public void A_lost_finalization_of_an_older_revision_does_not_supersede_a_later_finalized_artifact()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var older = document.Lineage.Revisions.ShouldHaveSingleItem();
        var later = DocumentFinalizationTestData.AddRevision(document, older.Id);
        DocumentFinalizationTestData.Finalize(document, later.Id, "later artifact"u8.ToArray());
        var recorded = DocumentFinalizationTestData.Recorded(document, older.Id, DocumentFinalizationTestData.Artifact);

        // Act
        var outcome = document.RestoreFinalization(recorded, new RenderedDocumentArtifact("edited content"u8.ToArray(), TestRenderer.Version));

        // Assert
        outcome.ShouldNotBe(DocumentReplayOutcome.Applied);
        later.Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        older.FinalizedAt.ShouldBeNull();
    }
}
