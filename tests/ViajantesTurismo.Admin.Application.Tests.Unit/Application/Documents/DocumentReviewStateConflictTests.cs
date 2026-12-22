using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentReviewStateConflictTests
{
    [Fact]
    public async Task BeginReview_defers_state_conflict_evidence_for_a_finalized_document()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.Finalized();
        var command = new BeginDocumentReviewCommand(scenario.Revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await scenario.BeginReviewHandler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.DocumentId.ShouldBe(scenario.Revision.Id);
        scenario.Revision.Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        scenario.Store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task RequestChanges_defers_state_conflict_evidence_for_a_draft_that_is_not_in_review()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.Draft();
        var command = new RequestDocumentChangesCommand(scenario.Revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await scenario.RequestChangesHandler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.DocumentId.ShouldBe(scenario.Revision.Id);
        scenario.Revision.Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
        scenario.Store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task Download_reports_an_unknown_document_as_not_found()
    {
        // Arrange
        var handler = new GetFinalizedDocumentArtifactHandler(new FakeDocumentStore());

        // Act
        var result = await handler.Handle(
            new GetFinalizedDocumentArtifactQuery(Guid.CreateVersion7()), TestContext.Current.CancellationToken);

        // Assert
        result.ErrorDetails.ShouldBe(DocumentErrors.DocumentNotFound().ErrorDetails);
    }
}
