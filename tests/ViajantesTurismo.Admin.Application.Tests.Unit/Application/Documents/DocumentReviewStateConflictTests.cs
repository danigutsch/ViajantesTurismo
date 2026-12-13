using ViajantesTurismo.Admin.Testing.Builders;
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
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Finalize(revision.Id, "artifact"u8.ToArray(), now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new BeginDocumentReviewCommandHandler(store, TimeProvider.System);
        var command = new BeginDocumentReviewCommand(revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.DocumentId.ShouldBe(revision.Id);
        revision.Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task RequestChanges_defers_state_conflict_evidence_for_a_draft_that_is_not_in_review()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow());
        var revision = document.Latest();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new RequestDocumentChangesCommandHandler(store, TimeProvider.System);
        var command = new RequestDocumentChangesCommand(revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.DocumentId.ShouldBe(revision.Id);
        revision.Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
        store.SaveCount.ShouldBe(0);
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
