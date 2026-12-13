using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[TestFocus(TestFocus.CoreBehavior)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentLineageBoundaryTests
{
    private static readonly DateTime Now = new(2026, 11, 29, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void A_lineage_marked_for_regeneration_makes_no_claim_about_a_revision_of_another_lineage()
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
        lineage.RequiresRegenerationOf(lost).ShouldBeTrue();
    }

    [Fact]
    public void A_lineage_cannot_be_created_for_a_document_type_that_is_not_defined()
    {
        // Arrange
        const DocumentType Undefined = (DocumentType)999;
        var context = DocumentAuditTestData.CreateContext();

        // Act
        var forBooking = DocumentLineage.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), Undefined, DocumentAudience.Customer, DocumentLineageTestData.CreateContent(), Now, context);
        var forTour = DocumentLineage.CreateForTour(Guid.CreateVersion7(), Guid.CreateVersion7(), Undefined, DocumentAudience.Prospect, DocumentLineageTestData.CreateTourContent(), Now, context);

        // Assert
        forBooking.ShouldBe(DocumentLineageErrors.InvalidDocumentType());
        forTour.ShouldBe(DocumentLineageErrors.InvalidDocumentType());
    }

    [Fact]
    public void A_lost_finalization_of_an_older_revision_does_not_supersede_a_later_finalized_artifact()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var older = lineage.Revisions.ShouldHaveSingleItem();
        var later = DocumentFinalizationTestData.AddRevision(lineage, older.Id);
        DocumentFinalizationTestData.Finalize(lineage, later.Id, "later artifact"u8.ToArray());
        var recorded = DocumentFinalizationTestData.Recorded(lineage, older.Id, DocumentFinalizationTestData.Artifact);

        // Act
        var outcome = lineage.RestoreFinalization(recorded, new RenderedDocumentArtifact("edited content"u8.ToArray(), TestRenderer.Version));

        // Assert
        outcome.ShouldNotBe(DocumentReplayOutcome.Applied);
        later.Status.ShouldBe(DocumentStatus.Finalized);
        older.FinalizedAt.ShouldBeNull();
    }
}
