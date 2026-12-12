using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[TestFocus(TestFocus.CoreBehavior)]
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentLineageVoidRestoreTests
{
    private static readonly DateTimeOffset VoidedAt = DocumentFinalizationTestData.FinalizedAt.AddHours(2);

    [Fact]
    public void A_restored_finalized_revision_is_voided_with_the_recorded_reason_and_time_and_without_an_audit_event()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var revision = lineage.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(lineage, revision.Id, DocumentFinalizationTestData.Artifact);
        var finalizedAt = revision.FinalizedAt;
        var version = lineage.Version;
        var recorded = new DocumentVoidRecord(revision.Id, lineage.Id, DocumentVoidReason.ApprovalWithdrawn, VoidedAt);

        // Act
        var outcome = lineage.RestoreVoid(recorded);
        var repeated = lineage.RestoreVoid(recorded);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Applied);
        repeated.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        revision.Status.ShouldBe(DocumentStatus.Voided);
        revision.VoidReason.ShouldBe(DocumentVoidReason.ApprovalWithdrawn);
        revision.UpdatedAt.ShouldBe(VoidedAt.UtcDateTime);
        revision.FinalizedAt.ShouldBe(finalizedAt);
        revision.HasAvailableFinalizedArtifact.ShouldBeFalse();
        lineage.HighestFinalizedRevision.ShouldBe(1);
        lineage.Version.ShouldBe(version + 1);
        lineage.GetDomainEvents().ShouldBeEmpty();
    }

    [Fact]
    public void A_revision_that_a_finalization_of_the_same_instant_superseded_on_the_restore_is_voided_as_at_the_source()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var first = lineage.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(lineage, first.Id, "older artifact"u8.ToArray());
        var second = DocumentFinalizationTestData.AddRevision(lineage, first.Id);
        DocumentFinalizationTestData.Finalize(lineage, second.Id, DocumentFinalizationTestData.Artifact);
        var recorded = new DocumentVoidRecord(first.Id, lineage.Id, DocumentVoidReason.AdministrativeVoid, VoidedAt);

        // Act
        var outcome = lineage.RestoreVoid(recorded);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Applied);
        first.Status.ShouldBe(DocumentStatus.Voided);
        first.VoidReason.ShouldBe(DocumentVoidReason.AdministrativeVoid);
        second.Status.ShouldBe(DocumentStatus.Finalized);
    }

    [Fact]
    public void A_void_of_a_revision_the_restore_lacks_changes_nothing()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var version = lineage.Version;
        var recorded = new DocumentVoidRecord(Guid.CreateVersion7(), lineage.Id, DocumentVoidReason.AdministrativeVoid, VoidedAt);

        // Act
        var outcome = lineage.RestoreVoid(recorded);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        lineage.Version.ShouldBe(version);
    }

    [Fact]
    public void A_void_of_a_revision_whose_finalization_the_restore_could_not_reproduce_keeps_the_lineage_marked_for_regeneration()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var revision = lineage.Revisions.ShouldHaveSingleItem();
        var finalization = DocumentFinalizationTestData.Recorded(lineage, revision.Id, DocumentFinalizationTestData.Artifact);
        lineage.RestoreFinalization(finalization, "edited content"u8.ToArray(), "renderer-1").ShouldBe(DocumentReplayOutcome.RegenerationRequired);
        var recorded = new DocumentVoidRecord(revision.Id, lineage.Id, DocumentVoidReason.AdministrativeVoid, VoidedAt);

        // Act
        var outcome = lineage.RestoreVoid(recorded);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        revision.IsFinalized.ShouldBeFalse();
        revision.VoidReason.ShouldBeNull();
        lineage.RegenerationRequiredRevisionId.ShouldBe(revision.Id);
    }

    [Fact]
    public void A_void_of_a_revision_the_restore_never_finalized_contradicts_the_history()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var revision = lineage.Revisions.ShouldHaveSingleItem();
        var recorded = new DocumentVoidRecord(revision.Id, lineage.Id, DocumentVoidReason.AdministrativeVoid, VoidedAt);

        // Act
        var outcome = lineage.RestoreVoid(recorded);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Missing);
        revision.Status.ShouldBe(DocumentStatus.DraftGenerated);
    }

    [Fact]
    public void A_void_with_a_reason_this_build_does_not_know_is_refused()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var revision = lineage.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(lineage, revision.Id, DocumentFinalizationTestData.Artifact);
        var recorded = new DocumentVoidRecord(revision.Id, lineage.Id, (DocumentVoidReason)99, VoidedAt);

        // Act
        var outcome = lineage.RestoreVoid(recorded);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Missing);
        revision.Status.ShouldBe(DocumentStatus.Finalized);
    }

    [Fact]
    public void DescribeVoid_names_the_voided_revision_its_lineage_the_reason_and_the_time_of_the_void()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var revision = lineage.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(lineage, revision.Id, DocumentFinalizationTestData.Artifact);
        var beforeVoid = lineage.DescribeVoid(revision.Id);
        lineage.Void(revision.Id, DocumentVoidReason.AdministrativeVoid, VoidedAt.UtcDateTime, DocumentAuditTestData.CreateContext()).IsSuccess.ShouldBeTrue();

        // Act
        var described = lineage.DescribeVoid(revision.Id);
        var unknown = lineage.DescribeVoid(Guid.CreateVersion7());

        // Assert
        beforeVoid.IsFailure.ShouldBeTrue();
        unknown.IsFailure.ShouldBeTrue();
        described.IsSuccess.ShouldBeTrue();
        var entry = described.Value;
        (entry.Kind, entry.TargetId, entry.DocumentLineageId, entry.ReasonCode, entry.OccurredAt)
            .ShouldBe((DocumentDispositionKind.RevisionVoided, revision.Id, lineage.Id, "AdministrativeVoid", VoidedAt));
    }
}
