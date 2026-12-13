using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[TestFocus(TestFocus.CoreBehavior)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentLineageFinalizationRestoreTests
{
    [Fact]
    public void A_restored_draft_that_renders_the_recorded_content_is_sealed_with_the_recorded_time_and_supersedes_the_older_artifact()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var first = lineage.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(lineage, first.Id, "older artifact"u8.ToArray());
        var second = DocumentFinalizationTestData.AddRevision(lineage, first.Id);
        var artifact = DocumentFinalizationTestData.Artifact;
        var recorded = DocumentFinalizationTestData.Recorded(lineage, second.Id, artifact);

        // Act
        var outcome = lineage.RestoreFinalization(recorded, new RenderedDocumentArtifact(artifact, TestRenderer.Version));

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Applied);
        second.Status.ShouldBe(DocumentStatus.Finalized);
        second.FinalizedAt.ShouldBe(DocumentFinalizationTestData.FinalizedAt.UtcDateTime);
        second.FinalizedArtifactSha256.ShouldBe(recorded.ContentSha256);
        second.FinalizedArtifactRendererVersion.ShouldBe(TestRenderer.Version);
        second.CopyFinalizedArtifactContent().ShouldNotBeNull().ToArray().ShouldBe(artifact);
        first.Status.ShouldBe(DocumentStatus.Superseded);
        lineage.HighestFinalizedRevision.ShouldBe(2);
        lineage.RequiresRegeneration.ShouldBeFalse();
        lineage.GetDomainEvents().ShouldBeEmpty();
    }

    [Fact]
    public void A_restored_draft_with_other_content_stays_unfinalized_and_can_no_longer_be_finalized()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var revision = lineage.Revisions.ShouldHaveSingleItem();
        var recorded = DocumentFinalizationTestData.Recorded(lineage, revision.Id, DocumentFinalizationTestData.Artifact);
        var now = DocumentFinalizationTestData.FinalizedAt.UtcDateTime.AddDays(1);
        var context = DocumentAuditTestData.CreateContext();

        // Act
        var outcome = lineage.RestoreFinalization(recorded, new RenderedDocumentArtifact("edited content"u8.ToArray(), TestRenderer.Version));
        var review = lineage.BeginReview(revision.Id, now, context);
        var approval = lineage.Approve(revision.Id, now, context);
        var check = lineage.EnsureCanFinalize(revision.Id);
        var finalization = lineage.Finalize(revision.Id, "edited content"u8.ToArray(), now, context, TestRenderer.Version);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        review.IsSuccess.ShouldBeTrue();
        approval.IsSuccess.ShouldBeTrue();
        check.ShouldBe(DocumentLineageErrors.RegenerationRequired());
        finalization.ShouldBe(DocumentLineageErrors.RegenerationRequired());
        finalization.Status.ShouldBe(ResultStatus.Conflict);
        revision.FinalizedAt.ShouldBeNull();
        revision.IsFinalized.ShouldBeFalse();
        lineage.RequiresRegeneration.ShouldBeTrue();
        lineage.RegenerationRequiredRevisionId.ShouldBe(revision.Id);
        lineage.HighestFinalizedRevision.ShouldBe(1);
    }

    [Fact]
    public void A_restored_draft_that_cannot_be_rendered_requires_regeneration()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var revision = lineage.Revisions.ShouldHaveSingleItem();
        var recorded = DocumentFinalizationTestData.Recorded(lineage, revision.Id, DocumentFinalizationTestData.Artifact);

        // Act
        var outcome = lineage.RestoreFinalization(recorded, rendered: null);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        revision.FinalizedAt.ShouldBeNull();
        lineage.RegenerationRequiredRevisionId.ShouldBe(revision.Id);
    }

    [Fact]
    public void A_finalized_revision_the_restore_lacks_marks_the_lineage_once()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var lostRevisionId = Guid.CreateVersion7();
        var recorded = DocumentFinalizationTestData.Recorded(lineage, lostRevisionId, DocumentFinalizationTestData.Artifact);

        // Act
        var first = lineage.RestoreFinalization(recorded, rendered: null);
        var repeated = lineage.RestoreFinalization(recorded, rendered: null);

        // Assert
        first.ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        repeated.ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        lineage.RegenerationRequiredRevisionId.ShouldBe(lostRevisionId);
        lineage.HighestFinalizedRevision.ShouldBe(lineage.HighestRevision);
    }

    [Fact]
    public void A_lost_finalization_supersedes_the_older_artifact_whether_the_restore_holds_the_lost_revision_or_not()
    {
        // Arrange
        var held = DocumentLineageTestData.Create();
        var heldFirst = held.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(held, heldFirst.Id, "older artifact"u8.ToArray());
        var heldSecond = DocumentFinalizationTestData.AddRevision(held, heldFirst.Id);
        var lacking = DocumentLineageTestData.Create();
        var lackingFirst = lacking.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(lacking, lackingFirst.Id, "older artifact"u8.ToArray());
        var artifact = DocumentFinalizationTestData.Artifact;

        // Act
        var heldOutcome = held.RestoreFinalization(
            DocumentFinalizationTestData.Recorded(held, heldSecond.Id, artifact), new RenderedDocumentArtifact("edited content"u8.ToArray(), TestRenderer.Version));
        var lackingOutcome = lacking.RestoreFinalization(
            DocumentFinalizationTestData.Recorded(lacking, Guid.CreateVersion7(), artifact), rendered: null);

        // Assert
        heldOutcome.ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        lackingOutcome.ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        heldFirst.Status.ShouldBe(DocumentStatus.Superseded);
        heldSecond.IsFinalized.ShouldBeFalse();
        held.HighestFinalizedRevision.ShouldBe(2);
        lackingFirst.Status.ShouldBe(DocumentStatus.Superseded);
        lackingFirst.HasAvailableFinalizedArtifact.ShouldBeFalse();
        lacking.HighestFinalizedRevision.ShouldBe(1);
    }

    [Fact]
    public void A_revision_the_restore_already_finalized_is_left_alone_when_it_holds_the_recorded_content_and_contradicts_the_history_otherwise()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var revision = lineage.Revisions.ShouldHaveSingleItem();
        var artifact = DocumentFinalizationTestData.Artifact;
        DocumentFinalizationTestData.Finalize(lineage, revision.Id, artifact);
        var finalizedAt = revision.FinalizedAt;

        // Act
        var same = lineage.RestoreFinalization(DocumentFinalizationTestData.Recorded(lineage, revision.Id, artifact), new RenderedDocumentArtifact(artifact, TestRenderer.Version));
        var other = lineage.RestoreFinalization(
            DocumentFinalizationTestData.Recorded(lineage, revision.Id, "other artifact"u8.ToArray()), new RenderedDocumentArtifact(artifact, TestRenderer.Version));

        // Assert
        same.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        other.ShouldBe(DocumentReplayOutcome.Missing);
        revision.FinalizedAt.ShouldBe(finalizedAt);
        lineage.RequiresRegeneration.ShouldBeFalse();
    }

    [Fact]
    public void A_recorded_finalization_older_than_a_revision_the_restore_finalized_contradicts_the_history()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var first = lineage.Revisions.ShouldHaveSingleItem();
        var second = DocumentFinalizationTestData.AddRevision(lineage, first.Id);
        DocumentFinalizationTestData.Finalize(lineage, second.Id, "newer artifact"u8.ToArray());
        var artifact = DocumentFinalizationTestData.Artifact;

        // Act
        var outcome = lineage.RestoreFinalization(DocumentFinalizationTestData.Recorded(lineage, first.Id, artifact), new RenderedDocumentArtifact(artifact, TestRenderer.Version));

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Missing);
        first.FinalizedAt.ShouldBeNull();
        second.Status.ShouldBe(DocumentStatus.Finalized);
    }

    [Fact]
    public void An_empty_rendered_artifact_is_never_sealed_even_when_its_digest_is_the_recorded_one()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var revision = lineage.Revisions.ShouldHaveSingleItem();
        byte[] empty = [];

        // Act
        var outcome = lineage.RestoreFinalization(DocumentFinalizationTestData.Recorded(lineage, revision.Id, empty), new RenderedDocumentArtifact(empty, TestRenderer.Version));

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Missing);
        revision.FinalizedAt.ShouldBeNull();
    }

    [Fact]
    public void A_regenerated_revision_can_be_finalized_and_clears_the_regeneration_mark()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var lost = lineage.Revisions.ShouldHaveSingleItem();
        var recorded = DocumentFinalizationTestData.Recorded(lineage, lost.Id, DocumentFinalizationTestData.Artifact);
        lineage.RestoreFinalization(recorded, rendered: null).ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        var regenerated = DocumentFinalizationTestData.AddRevision(lineage, lost.Id);

        // Act
        DocumentFinalizationTestData.Finalize(lineage, regenerated.Id, "regenerated artifact"u8.ToArray());

        // Assert
        regenerated.Status.ShouldBe(DocumentStatus.Finalized);
        lost.IsFinalized.ShouldBeFalse();
        lineage.RequiresRegeneration.ShouldBeFalse();
        lineage.RegenerationRequiredRevisionId.ShouldBeNull();
        lineage.HighestFinalizedRevision.ShouldBe(2);
    }

    [Fact]
    public void DescribeFinalization_names_the_revision_the_lineage_the_digest_and_a_fixed_reason_code_only()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var revision = lineage.Revisions.ShouldHaveSingleItem();
        var artifact = DocumentFinalizationTestData.Artifact;
        DocumentFinalizationTestData.Finalize(lineage, revision.Id, artifact);

        // Act
        var described = lineage.DescribeFinalization(revision.Id);

        // Assert
        described.IsSuccess.ShouldBeTrue();
        var entry = described.Value;
        entry.Kind.ShouldBe(DocumentDispositionKind.RevisionFinalized);
        entry.TargetId.ShouldBe(revision.Id);
        entry.DocumentLineageId.ShouldBe(lineage.Id);
        entry.ContentSha256.ShouldBe(DocumentArtifactBody.ComputeSha256(artifact));
        entry.ReasonCode.ShouldBe(DocumentDispositionEntry.FinalizationReasonCode);
        entry.OccurredAt.ShouldBe(new DateTimeOffset(revision.FinalizedAt.ShouldNotBeNull(), TimeSpan.Zero));
        entry.ActorId.ShouldBeNull();
        entry.PurposeCode.ShouldBeNull();
        entry.AuthorityReference.ShouldBeNull();
    }

    [Fact]
    public void DescribeFinalization_refuses_an_unfinalized_and_an_absent_revision()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var revision = lineage.Revisions.ShouldHaveSingleItem();

        // Act
        var unfinalized = lineage.DescribeFinalization(revision.Id);
        var absent = lineage.DescribeFinalization(Guid.CreateVersion7());

        // Assert
        unfinalized.ShouldBe(DocumentDispositionHistoryErrors.InvalidEntry().ConvertError<DocumentDispositionEntry>());
        absent.ShouldBe(DocumentDispositionHistoryErrors.InvalidEntry().ConvertError<DocumentDispositionEntry>());
    }

    [Fact]
    public void A_finalized_draft_refuses_a_second_seal()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var revision = lineage.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(lineage, revision.Id, DocumentFinalizationTestData.Artifact);
        var sealedDigest = revision.FinalizedArtifactSha256;

        // Act
        var result = revision.RestoreFinalization(new RenderedDocumentArtifact("other artifact"u8.ToArray(), TestRenderer.Version), DocumentFinalizationTestData.FinalizedAt.UtcDateTime);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        revision.FinalizedArtifactSha256.ShouldBe(sealedDigest);
    }
}
