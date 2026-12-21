using SharedKernel.DocumentWorkflow;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentLifecycleCommandHandlerTests
{
    [Fact]
    public async Task BeginReview_saves_eligible_draft()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.Draft();
        var command = new BeginDocumentReviewCommand(scenario.Revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await scenario.BeginReviewHandler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Revision.Status.ShouldBe(DocumentLifecycleStatus.InReview);
        scenario.Store.ShouldHaveSavedOnce(DocumentLifecycleOperation.BeginReview);
    }

    [Fact]
    public async Task BeginReview_rejects_missing_audit_context_before_mutation()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.Draft();
        var command = new BeginDocumentReviewCommand(scenario.Revision.Id, null!);

        // Act
        var result = await scenario.BeginReviewHandler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Revision.Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
        scenario.Store.ShouldBeUntouched();
        command.TakeRejectionAudit().ShouldBeNull();
    }

    [Fact]
    public async Task BeginReview_defers_a_redacted_audit_when_the_draft_is_missing()
    {
        // Arrange
        var command = new BeginDocumentReviewCommand(Guid.CreateVersion7(), DocumentAuditTestData.CreateContext());
        var handler = new BeginDocumentReviewCommandHandler(new FakeDocumentStore(), TimeProvider.System);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        command.TakeRejectionAudit().ShouldBeRedactedNotFound();
    }

    [Fact]
    public async Task Void_saves_finalized_draft()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.Finalized();
        var command = new VoidDocumentCommand(scenario.Revision.Id, DocumentVoidReason.AdministrativeVoid, DocumentAuditTestData.CreateContext());

        // Act
        var result = await scenario.VoidHandler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Revision.Status.ShouldBe(DocumentLifecycleStatus.Voided);
        scenario.Store.ShouldHaveSavedOnce(DocumentLifecycleOperation.Void);
    }

    [Fact]
    public async Task Void_defers_validation_evidence_for_an_invalid_reason()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.Finalized();
        var command = new VoidDocumentCommand(scenario.Revision.Id, (DocumentVoidReason)99, DocumentAuditTestData.CreateContext());

        // Act
        var result = await scenario.VoidHandler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.Invalid);
        command.TakeRejectionAudit().ShouldRecord(DocumentAuditReasonCode.ValidationRejected);
        scenario.Store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task Approve_saves_document_in_review()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.InReview();

        // Act
        var result = await scenario.ApproveHandler
            .Handle(new ApproveDocumentCommand(scenario.Revision.Id, DocumentAuditTestData.CreateContext()), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Revision.Status.ShouldBe(DocumentLifecycleStatus.Approved);
        scenario.Store.ShouldHaveSavedOnce(DocumentLifecycleOperation.Approve);
    }

    [Fact]
    public async Task Approve_rejects_a_stale_source_and_defers_rejection_evidence_without_mutating()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.InReview();
        scenario.Sources.Version = "CHANGED-SOURCE-VERSION";
        var command = new ApproveDocumentCommand(scenario.Revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await scenario.ApproveHandler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.Conflict);
        scenario.Revision.Status.ShouldBe(DocumentLifecycleStatus.InReview);
        command.TakeRejectionAudit().ShouldRecord(DocumentAuditReasonCode.StateConflict);
    }

    [Fact]
    public async Task Approve_rejects_a_stale_template_and_defers_rejection_evidence_without_mutating()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.InReview(templateVersion: "0");
        var command = new ApproveDocumentCommand(scenario.Revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await scenario.ApproveHandler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(DocumentErrors.TemplateChangedSinceDraft().ErrorDetails!.Detail);
        scenario.Revision.Status.ShouldBe(DocumentLifecycleStatus.InReview);
        command.TakeRejectionAudit().ShouldRecord(DocumentAuditReasonCode.StateConflict);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Approve_reports_the_state_conflict_before_a_changed_source_for_a_retired_document(bool voided)
    {
        // Arrange
        var scenario = voided ? DocumentRevisionScenario.Voided() : DocumentRevisionScenario.Finalized();
        var status = scenario.Revision.Status;
        scenario.Sources.Version = "CHANGED-SOURCE-VERSION";
        var command = new ApproveDocumentCommand(scenario.Revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await scenario.ApproveHandler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.Conflict);
        scenario.Revision.Status.ShouldBe(status);
        command.TakeRejectionAudit().ShouldRecord(DocumentAuditReasonCode.StateConflict);
    }

    [Fact]
    public async Task Approve_reports_a_missing_tour_with_the_tour_not_found_audit_reason()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.InReview();
        scenario.Sources.MissingSource = DocumentSourceKind.Tour;
        var command = new ApproveDocumentCommand(scenario.Revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await scenario.ApproveHandler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.NotFound);
        scenario.Revision.Status.ShouldBe(DocumentLifecycleStatus.InReview);
        command.TakeRejectionAudit().ShouldRecord(DocumentAuditReasonCode.TourNotFound);
    }

    [Fact]
    public async Task Approve_reports_a_missing_source_and_defers_rejection_evidence_without_mutating()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.InReview();
        scenario.Sources.MissingSource = DocumentSourceKind.Booking;
        var command = new ApproveDocumentCommand(scenario.Revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await scenario.ApproveHandler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.NotFound);
        scenario.Revision.Status.ShouldBe(DocumentLifecycleStatus.InReview);
        command.TakeRejectionAudit().ShouldRecord(DocumentAuditReasonCode.BookingNotFound);
    }

    [Fact]
    public async Task Approve_rejects_missing_audit_context_before_mutation()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.InReview();
        var command = new ApproveDocumentCommand(scenario.Revision.Id, null!);

        // Act
        var result = await scenario.ApproveHandler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Revision.Status.ShouldBe(DocumentLifecycleStatus.InReview);
        scenario.Store.ShouldBeUntouched();
        command.TakeRejectionAudit().ShouldBeNull();
    }

    [Fact]
    public async Task Approve_rejects_missing_document_and_defers_rejection_evidence()
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        var auditContext = DocumentAuditTestData.CreateContext();

        var command = new ApproveDocumentCommand(documentId, auditContext);

        // Act
        var result = await new ApproveDocumentCommandHandler(new FakeDocumentStore(), TimeProvider.System, new FakeDocumentSourceVersionReader())
            .Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        command.TakeRejectionAudit().ShouldBeRedactedNotFound();
    }

    [Fact]
    public async Task RequestChanges_saves_document_in_review()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.InReview();
        var command = new RequestDocumentChangesCommand(scenario.Revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await scenario.RequestChangesHandler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Revision.Status.ShouldBe(DocumentLifecycleStatus.ChangesRequested);
        scenario.Store.ShouldHaveSavedOnce(DocumentLifecycleOperation.RequestChanges);
    }

    [Fact]
    public async Task RequestChanges_rejects_missing_audit_context_before_mutation()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.InReview();
        var command = new RequestDocumentChangesCommand(scenario.Revision.Id, null!);

        // Act
        var result = await scenario.RequestChangesHandler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Revision.Status.ShouldBe(DocumentLifecycleStatus.InReview);
        scenario.Store.ShouldBeUntouched();
        command.TakeRejectionAudit().ShouldBeNull();
    }

    [Fact]
    public async Task RequestChanges_defers_redacted_rejection_evidence_for_a_missing_document()
    {
        // Arrange
        var handler = new RequestDocumentChangesCommandHandler(new FakeDocumentStore(), TimeProvider.System);
        var command = new RequestDocumentChangesCommand(Guid.CreateVersion7(), DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        command.TakeRejectionAudit().ShouldBeRedactedNotFound();
    }

    [Fact]
    public async Task Void_defers_redacted_rejection_evidence_for_a_missing_draft()
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        var auditContext = DocumentAuditTestData.CreateContext();

        var command = new VoidDocumentCommand(documentId, DocumentVoidReason.AdministrativeVoid, auditContext);

        // Act
        var result = await new VoidDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), new FakeDocumentStore(), TimeProvider.System)
            .Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        command.TakeRejectionAudit().ShouldBeRedactedNotFound();
    }

    [Fact]
    public async Task Void_rejects_missing_audit_context_before_mutation()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.Finalized();
        var command = new VoidDocumentCommand(scenario.Revision.Id, DocumentVoidReason.AdministrativeVoid, null!);

        // Act
        var result = await scenario.VoidHandler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Revision.Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        scenario.Store.ShouldBeUntouched();
        command.TakeRejectionAudit().ShouldBeNull();
    }

    [Fact]
    public async Task UpdateField_saves_editable_field_override()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.Draft();

        // Act
        var result = await scenario.UpdateFieldHandler
            .Handle(new UpdateDocumentFieldCommand(scenario.Revision.Id, "greeting", "Welcome", DocumentAuditTestData.CreateContext()), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Revision.Content.FindField("greeting").ShouldNotBeNull().RenderedValue.ShouldBe("Welcome");
        scenario.Store.AuditEntries.Select(static entry => entry.Operation)
            .ShouldBe([DocumentLifecycleOperation.BeginReview, DocumentLifecycleOperation.EditField]);
        scenario.Store.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task UpdateField_defers_state_conflict_evidence_for_an_immutable_document()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.Finalized();
        var command = new UpdateDocumentFieldCommand(scenario.Revision.Id, "greeting", "Welcome", DocumentAuditTestData.CreateContext());

        // Act
        var result = await scenario.UpdateFieldHandler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.Conflict);
        scenario.Revision.Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        command.TakeRejectionAudit().ShouldRecord(DocumentAuditReasonCode.StateConflict);
        scenario.Store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task UpdateField_rejects_and_defers_validation_evidence_for_a_null_value()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.Draft();
        var command = new UpdateDocumentFieldCommand(scenario.Revision.Id, "greeting", null, DocumentAuditTestData.CreateContext());

        // Act
        var result = await scenario.UpdateFieldHandler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.Invalid);
        command.TakeRejectionAudit().ShouldRecord(DocumentAuditReasonCode.ValidationRejected);
        scenario.Store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task UpdateField_rejects_missing_audit_context_before_mutation()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.Draft();
        var originalValue = scenario.Revision.Content.FindField("greeting").ShouldNotBeNull().RenderedValue;
        var command = new UpdateDocumentFieldCommand(scenario.Revision.Id, "greeting", "Changed", null!);

        // Act
        var result = await scenario.UpdateFieldHandler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Revision.Content.FindField("greeting").ShouldNotBeNull().RenderedValue.ShouldBe(originalValue);
        scenario.Store.ShouldBeUntouched();
        command.TakeRejectionAudit().ShouldBeNull();
    }

    [Fact]
    public async Task UpdateField_rejects_missing_document_and_defers_rejection_evidence()
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        var auditContext = DocumentAuditTestData.CreateContext();

        var command = new UpdateDocumentFieldCommand(documentId, "greeting", "Welcome", auditContext);

        // Act
        var result = await new UpdateDocumentFieldCommandHandler(new FakeDocumentStore(), TimeProvider.System)
            .Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        command.TakeRejectionAudit().ShouldBeRedactedNotFound();
    }
}
