using SharedKernel.DocumentWorkflow;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[TestFocus(TestFocus.CoreBehavior)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class TravelDocumentVoidRestoreTests
{
    private static readonly DateTimeOffset VoidedAt = DocumentFinalizationTestData.FinalizedAt.AddHours(2);

    [Fact]
    public void A_restored_finalized_revision_is_voided_with_the_recorded_reason_and_time_and_without_an_audit_event()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Lineage.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(document, revision.Id, DocumentFinalizationTestData.Artifact);
        var finalizedAt = revision.FinalizedAt;
        var recorded = new DocumentVoidRecord(revision.Id, document.Id, DocumentVoidReason.ApprovalWithdrawn, VoidedAt);

        // Act
        var outcome = document.RestoreVoid(recorded);
        var repeated = document.RestoreVoid(recorded);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Applied);
        revision = document.Revision(revision.Id);
        repeated.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        revision.Status.ShouldBe(DocumentLifecycleStatus.Voided);
        revision.VoidReason.ShouldBe(nameof(DocumentVoidReason.ApprovalWithdrawn));
        revision.UpdatedAt.ShouldBe(VoidedAt);
        revision.FinalizedAt.ShouldBe(finalizedAt);
        revision.IsFinalized.ShouldBeFalse();
        document.Lineage.HighestFinalizedRevision.ShouldBe(1);
        document.Lineage.PendingAuditEntries.ShouldBeEmpty();
    }

    [Fact]
    public void A_revision_that_a_finalization_of_the_same_instant_superseded_on_the_restore_is_voided_as_at_the_source()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var first = document.Lineage.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(document, first.Id, "older artifact"u8.ToArray());
        var second = DocumentFinalizationTestData.AddRevision(document, first.Id);
        DocumentFinalizationTestData.Finalize(document, second.Id, DocumentFinalizationTestData.Artifact);
        var recorded = new DocumentVoidRecord(first.Id, document.Id, DocumentVoidReason.AdministrativeVoid, VoidedAt);

        // Act
        var outcome = document.RestoreVoid(recorded);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Applied);
        first = document.Revision(first.Id);
        first.Status.ShouldBe(DocumentLifecycleStatus.Voided);
        first.VoidReason.ShouldBe(nameof(DocumentVoidReason.AdministrativeVoid));
        document.Revision(second.Id).Status.ShouldBe(DocumentLifecycleStatus.Finalized);
    }

    [Fact]
    public void A_void_of_a_revision_the_restore_lacks_changes_nothing()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var recorded = new DocumentVoidRecord(Guid.CreateVersion7(), document.Id, DocumentVoidReason.AdministrativeVoid, VoidedAt);

        // Act
        var outcome = document.RestoreVoid(recorded);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
    }

    [Fact]
    public void A_void_of_a_revision_whose_finalization_the_restore_could_not_reproduce_keeps_the_lineage_marked_for_regeneration()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Lineage.Revisions.ShouldHaveSingleItem();
        var finalization = DocumentFinalizationTestData.Recorded(document, revision.Id, DocumentFinalizationTestData.Artifact);
        document.RestoreFinalization(finalization, new RenderedDocumentArtifact("edited content"u8.ToArray(), TestRenderer.Version)).ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        var recorded = new DocumentVoidRecord(revision.Id, document.Id, DocumentVoidReason.AdministrativeVoid, VoidedAt);

        // Act
        var outcome = document.RestoreVoid(recorded);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        revision.IsFinalized.ShouldBeFalse();
        revision.VoidReason.ShouldBeNull();
        document.Lineage.RegenerationRequiredRevisionId.ShouldBe(revision.Id);
    }

    [Fact]
    public void A_void_of_a_revision_the_restore_never_finalized_contradicts_the_history()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Lineage.Revisions.ShouldHaveSingleItem();
        var recorded = new DocumentVoidRecord(revision.Id, document.Id, DocumentVoidReason.AdministrativeVoid, VoidedAt);

        // Act
        var outcome = document.RestoreVoid(recorded);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Missing);
        revision.Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
    }

    [Fact]
    public void A_void_with_a_reason_this_build_does_not_know_is_refused()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Lineage.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(document, revision.Id, DocumentFinalizationTestData.Artifact);
        var recorded = new DocumentVoidRecord(revision.Id, document.Id, (DocumentVoidReason)99, VoidedAt);

        // Act
        var outcome = document.RestoreVoid(recorded);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Missing);
        revision.Status.ShouldBe(DocumentLifecycleStatus.Finalized);
    }

    [Fact]
    public void DescribeVoid_names_the_voided_revision_its_lineage_the_reason_and_the_time_of_the_void()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Lineage.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(document, revision.Id, DocumentFinalizationTestData.Artifact);
        var beforeVoid = document.DescribeVoid(revision.Id);
        document.Void(revision.Id, DocumentVoidReason.AdministrativeVoid, VoidedAt, DocumentAuditTestData.CreateContext()).IsSuccess.ShouldBeTrue();

        // Act
        var described = document.DescribeVoid(revision.Id);
        var unknown = document.DescribeVoid(Guid.CreateVersion7());

        // Assert
        beforeVoid.IsFailure.ShouldBeTrue();
        unknown.IsFailure.ShouldBeTrue();
        described.IsSuccess.ShouldBeTrue();
        var entry = described.Value;
        (entry.Kind, entry.TargetId, entry.DocumentLineageId, entry.ReasonCode, entry.OccurredAt)
            .ShouldBe((DocumentDispositionKind.RevisionVoided, revision.Id, document.Id, "AdministrativeVoid", VoidedAt));
    }
}
