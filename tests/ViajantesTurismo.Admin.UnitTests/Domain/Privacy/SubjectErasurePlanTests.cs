using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.UnitTests.Domain.Privacy;

public sealed class SubjectErasurePlanTests
{
    private static readonly DateTime CreatedAt = new(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void An_unheld_subject_erases_unfinalized_revisions_and_keeps_finalized_ones_as_a_retention_exception()
    {
        // Arrange
        var lineage = Guid.CreateVersion7();
        var draft = SubjectRequestTestData.Document(lineage, DocumentStatus.InReview, finalizedAt: null);
        var finalized = SubjectRequestTestData.Document(lineage, DocumentStatus.Finalized, CreatedAt);
        var superseded = SubjectRequestTestData.Document(Guid.CreateVersion7(), DocumentStatus.Superseded, CreatedAt);
        var inventory = new SubjectRecordInventory(Guid.CreateVersion7(), [draft, finalized, superseded]);

        // Act
        var plan = SubjectErasurePlan.For(inventory, new HashSet<Guid>());
        var outcome = plan.Complete(1);

        // Assert
        plan.Refusal.ShouldBeNull();
        plan.DraftRevisionIds.ShouldBe([draft.DocumentId]);
        plan.RetainedFinalizedRevisions.ShouldBe(2);
        outcome.ShouldBe(SubjectErasureOutcome.Erased(1, 2));
    }

    [Fact]
    public void A_hold_on_any_of_the_subjects_lineages_refuses_the_whole_erasure()
    {
        // Arrange
        var held = Guid.CreateVersion7();
        var inventory = new SubjectRecordInventory(
            Guid.CreateVersion7(),
            [SubjectRequestTestData.Document(Guid.CreateVersion7(), DocumentStatus.DraftGenerated, null), SubjectRequestTestData.Document(held, DocumentStatus.Finalized, CreatedAt)]);

        // Act
        var plan = SubjectErasurePlan.For(inventory, new HashSet<Guid> { held });

        // Assert
        plan.Refusal.ShouldBe(SubjectRequestRefusalReason.DispositionHold);
        plan.DraftRevisionIds.ShouldBeEmpty();
        plan.Complete(0).ShouldBe(SubjectErasureOutcome.Refused(SubjectRequestRefusalReason.DispositionHold));
    }

    [Fact]
    public void The_inventory_lists_each_document_lineage_once()
    {
        // Arrange
        var lineage = Guid.CreateVersion7();
        var inventory = new SubjectRecordInventory(
            Guid.CreateVersion7(),
            [SubjectRequestTestData.Document(lineage, DocumentStatus.Finalized, CreatedAt), SubjectRequestTestData.Document(lineage, DocumentStatus.DraftGenerated, null)]);

        // Act
        var lineages = inventory.DocumentLineageIds;

        // Assert
        lineages.ShouldHaveSingleItem().ShouldBe(lineage);
    }

}
