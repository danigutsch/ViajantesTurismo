using ViajantesTurismo.Admin.Testing.Builders;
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
        var document = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow());
        var revision = document.Latest();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new BeginDocumentReviewCommandHandler(store, TimeProvider.System);
        var command = new BeginDocumentReviewCommand(revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        revision.Status.ShouldBe(DocumentLifecycleStatus.InReview);
        var auditEvent = store.AuditEntries.ShouldHaveSingleItem();
        auditEvent.Operation.ShouldBe(DocumentLifecycleOperation.BeginReview);
        store.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task BeginReview_rejects_missing_audit_context_before_mutation()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow());
        var revision = document.Latest();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new BeginDocumentReviewCommandHandler(store, TimeProvider.System);
        var command = new BeginDocumentReviewCommand(revision.Id, null!);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        revision.Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
        store.LastLoadedDocument.ShouldBeNull();
        command.TakeRejectionAudit().ShouldBeNull();
        store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task BeginReview_defers_a_redacted_audit_when_the_draft_is_missing()
    {
        // Arrange
        var command = new BeginDocumentReviewCommand(Guid.CreateVersion7(), DocumentAuditTestData.CreateContext());
        var handler = new BeginDocumentReviewCommandHandler(new FakeDocumentStore(), TimeProvider.System);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();

        // Assert
        result.IsFailure.ShouldBeTrue();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.DocumentNotFound);
        audit.DocumentId.ShouldBeNull();
        audit.BookingId.ShouldBeNull();
        audit.DocumentRevision.ShouldBeNull();
        audit.DocumentLineageId.ShouldBeNull();
    }

    [Fact]
    public async Task Void_saves_finalized_draft()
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
        var handler = new VoidDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, TimeProvider.System);
        var command = new VoidDocumentCommand(revision.Id, DocumentVoidReason.AdministrativeVoid, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        revision.Status.ShouldBe(DocumentLifecycleStatus.Voided);
        var auditEvent = store.AuditEntries.ShouldHaveSingleItem();
        auditEvent.Operation.ShouldBe(DocumentLifecycleOperation.Void);
        store.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task Void_defers_validation_evidence_for_an_invalid_reason()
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
        var handler = new VoidDocumentCommandHandler(
            new FakeDocumentDispositionHistoryStore(),
            store,
            TimeProvider.System);

        var command = new VoidDocumentCommand(revision.Id, (DocumentVoidReason)99, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.Invalid);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
        store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task Approve_saves_document_in_review()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);

        // Act
        var result = await new ApproveDocumentCommandHandler(store, TimeProvider.System, new FakeDocumentSourceVersionReader())
            .Handle(new ApproveDocumentCommand(revision.Id, DocumentAuditTestData.CreateContext()), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        revision.Status.ShouldBe(DocumentLifecycleStatus.Approved);
        var auditEvent = store.AuditEntries.ShouldHaveSingleItem();
        auditEvent.Operation.ShouldBe(DocumentLifecycleOperation.Approve);
        store.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task Approve_rejects_a_stale_source_and_defers_rejection_evidence_without_mutating()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new ApproveDocumentCommandHandler(
            store,
            TimeProvider.System,
            new FakeDocumentSourceVersionReader("CHANGED-SOURCE-VERSION"));

        var command = new ApproveDocumentCommand(revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.Conflict);
        revision.Status.ShouldBe(DocumentLifecycleStatus.InReview);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
    }

    [Fact]
    public async Task Approve_rejects_a_stale_template_and_defers_rejection_evidence_without_mutating()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now, templateVersion: "0");
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new ApproveDocumentCommandHandler(
            store,
            TimeProvider.System,
            new FakeDocumentSourceVersionReader());

        var command = new ApproveDocumentCommand(revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(DocumentErrors.TemplateChangedSinceDraft().ErrorDetails!.Detail);
        revision.Status.ShouldBe(DocumentLifecycleStatus.InReview);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Approve_reports_the_state_conflict_before_a_changed_source_for_a_retired_document(bool voided)
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Finalize(revision.Id, "artifact"u8.ToArray(), now).IsSuccess.ShouldBeTrue();
        if (voided)
        {
            document.Void(revision.Id, DocumentVoidReason.AdministrativeVoid, now, DocumentAuditTestData.CreateContext()).IsSuccess.ShouldBeTrue();
        }

        var status = revision.Status;
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new ApproveDocumentCommandHandler(
            store,
            TimeProvider.System,
            new FakeDocumentSourceVersionReader("CHANGED-SOURCE-VERSION"));

        var command = new ApproveDocumentCommand(revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.Conflict);
        revision.Status.ShouldBe(status);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
    }

    [Fact]
    public async Task Approve_reports_a_missing_tour_with_the_tour_not_found_audit_reason()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new ApproveDocumentCommandHandler(
            store,
            TimeProvider.System,
            new FakeDocumentSourceVersionReader { MissingSource = DocumentSourceKind.Tour });

        var command = new ApproveDocumentCommand(revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.NotFound);
        revision.Status.ShouldBe(DocumentLifecycleStatus.InReview);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.TourNotFound);
    }

    [Fact]
    public async Task Approve_reports_a_missing_source_and_defers_rejection_evidence_without_mutating()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new ApproveDocumentCommandHandler(
            store,
            TimeProvider.System,
            new FakeDocumentSourceVersionReader { MissingSource = DocumentSourceKind.Booking });

        var command = new ApproveDocumentCommand(revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.NotFound);
        revision.Status.ShouldBe(DocumentLifecycleStatus.InReview);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.BookingNotFound);
    }

    [Fact]
    public async Task Approve_rejects_missing_audit_context_before_mutation()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new ApproveDocumentCommandHandler(
            store,
            TimeProvider.System,
            new FakeDocumentSourceVersionReader());

        var command = new ApproveDocumentCommand(revision.Id, null!);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        revision.Status.ShouldBe(DocumentLifecycleStatus.InReview);
        store.LastLoadedDocument.ShouldBeNull();
        command.TakeRejectionAudit().ShouldBeNull();
        store.SaveCount.ShouldBe(0);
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
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();

        // Assert
        result.IsFailure.ShouldBeTrue();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.DocumentNotFound);
        audit.DocumentId.ShouldBeNull();
        audit.BookingId.ShouldBeNull();
        audit.DocumentRevision.ShouldBeNull();
        audit.DocumentLineageId.ShouldBeNull();
    }

    [Fact]
    public async Task RequestChanges_saves_document_in_review()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new RequestDocumentChangesCommandHandler(store, TimeProvider.System);
        var command = new RequestDocumentChangesCommand(revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        revision.Status.ShouldBe(DocumentLifecycleStatus.ChangesRequested);
        var auditEvent = store.AuditEntries.ShouldHaveSingleItem();
        auditEvent.Operation.ShouldBe(DocumentLifecycleOperation.RequestChanges);
        store.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task RequestChanges_rejects_missing_audit_context_before_mutation()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new RequestDocumentChangesCommandHandler(store, TimeProvider.System);
        var command = new RequestDocumentChangesCommand(revision.Id, null!);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        revision.Status.ShouldBe(DocumentLifecycleStatus.InReview);
        store.LastLoadedDocument.ShouldBeNull();
        command.TakeRejectionAudit().ShouldBeNull();
        store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task RequestChanges_defers_redacted_rejection_evidence_for_a_missing_document()
    {
        // Arrange
        var handler = new RequestDocumentChangesCommandHandler(new FakeDocumentStore(), TimeProvider.System);
        var command = new RequestDocumentChangesCommand(Guid.CreateVersion7(), DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();

        // Assert
        result.IsFailure.ShouldBeTrue();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.DocumentNotFound);
        audit.DocumentId.ShouldBeNull();
        audit.BookingId.ShouldBeNull();
        audit.DocumentRevision.ShouldBeNull();
        audit.DocumentLineageId.ShouldBeNull();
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
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();

        // Assert
        result.IsFailure.ShouldBeTrue();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.DocumentNotFound);
        audit.DocumentId.ShouldBeNull();
        audit.BookingId.ShouldBeNull();
        audit.DocumentRevision.ShouldBeNull();
        audit.DocumentLineageId.ShouldBeNull();
    }

    [Fact]
    public async Task Void_rejects_missing_audit_context_before_mutation()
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
        var handler = new VoidDocumentCommandHandler(
            new FakeDocumentDispositionHistoryStore(),
            store,
            TimeProvider.System);

        var command = new VoidDocumentCommand(revision.Id, DocumentVoidReason.AdministrativeVoid, null!);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        revision.Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        store.LastLoadedDocument.ShouldBeNull();
        command.TakeRejectionAudit().ShouldBeNull();
        store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task UpdateField_saves_editable_field_override()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow());
        var revision = document.Latest();
        var store = new FakeDocumentStore();
        store.Add(document);

        // Act
        var result = await new UpdateDocumentFieldCommandHandler(store, TimeProvider.System)
            .Handle(new UpdateDocumentFieldCommand(revision.Id, "greeting", "Welcome", DocumentAuditTestData.CreateContext()), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        revision.Content.FindField("greeting").ShouldNotBeNull().RenderedValue.ShouldBe("Welcome");
        store.AuditEntries.Select(static entry => entry.Operation)
            .ShouldBe([DocumentLifecycleOperation.BeginReview, DocumentLifecycleOperation.EditField]);
        store.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task UpdateField_defers_state_conflict_evidence_for_an_immutable_document()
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
        var handler = new UpdateDocumentFieldCommandHandler(
            store,
            TimeProvider.System);

        var command = new UpdateDocumentFieldCommand(revision.Id, "greeting", "Welcome", DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.Conflict);
        revision.Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task UpdateField_rejects_and_defers_validation_evidence_for_a_null_value()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow());
        var revision = document.Latest();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new UpdateDocumentFieldCommandHandler(
            store,
            TimeProvider.System);

        var command = new UpdateDocumentFieldCommand(revision.Id, "greeting", null, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(SharedKernel.Results.ResultStatus.Invalid);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
        store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task UpdateField_rejects_missing_audit_context_before_mutation()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow());
        var revision = document.Latest();
        var originalValue = revision.Content.FindField("greeting").ShouldNotBeNull().RenderedValue;
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new UpdateDocumentFieldCommandHandler(
            store,
            TimeProvider.System);

        var command = new UpdateDocumentFieldCommand(revision.Id, "greeting", "Changed", null!);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        revision.Content.FindField("greeting").ShouldNotBeNull().RenderedValue.ShouldBe(originalValue);
        store.LastLoadedDocument.ShouldBeNull();
        command.TakeRejectionAudit().ShouldBeNull();
        store.SaveCount.ShouldBe(0);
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
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();

        // Assert
        result.IsFailure.ShouldBeTrue();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.DocumentNotFound);
        audit.DocumentId.ShouldBeNull();
        audit.BookingId.ShouldBeNull();
        audit.DocumentRevision.ShouldBeNull();
        audit.DocumentLineageId.ShouldBeNull();
    }
}
