using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;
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
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var document = DocumentDraftTestData.Create(now);
        document.BeginReview(now).IsSuccess.ShouldBeTrue();
        document.Approve(now).IsSuccess.ShouldBeTrue();
        document.Finalize("artifact"u8.ToArray(), now, TestRenderer.Version).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new BeginDocumentReviewCommandHandler(store, unitOfWork, TimeProvider.System);
        var command = new BeginDocumentReviewCommand(document.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.DocumentId.ShouldBe(document.Id);
        document.Status.ShouldBe(DocumentStatus.Finalized);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task RequestChanges_defers_state_conflict_evidence_for_a_draft_that_is_not_in_review()
    {
        // Arrange
        var document = DocumentDraftTestData.Create(TimeProvider.System.GetUtcNow().UtcDateTime);
        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new RequestDocumentChangesCommandHandler(store, unitOfWork, TimeProvider.System);
        var command = new RequestDocumentChangesCommand(document.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.DocumentId.ShouldBe(document.Id);
        document.Status.ShouldBe(DocumentStatus.DraftGenerated);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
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
