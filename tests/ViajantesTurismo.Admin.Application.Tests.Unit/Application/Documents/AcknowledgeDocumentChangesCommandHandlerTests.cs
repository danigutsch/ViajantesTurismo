using ViajantesTurismo.Admin.Testing.Builders;
using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class AcknowledgeDocumentChangesCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 20, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Acknowledge_saves_the_acknowledgement_and_unblocks_approval()
    {
        // Arrange
        var (store, document, revision) = DocumentManualReviewTestData.CreateStoreWithChangedRevision();
        var acknowledge = new AcknowledgeDocumentChangesCommandHandler(store);
        var approve = new ApproveDocumentCommandHandler(
            store, TimeProvider.System, new FakeDocumentSourceVersionReader("SOURCE-VERSION-2"));

        // Act
        var acknowledged = await acknowledge.Handle(
            new AcknowledgeDocumentChangesCommand(revision.Id, DocumentAuditTestData.CreateContext()),
            CancellationToken.None);
        var approved = await approve.Handle(
            new ApproveDocumentCommand(revision.Id, DocumentAuditTestData.CreateContext()),
            CancellationToken.None);

        // Assert
        acknowledged.IsSuccess.ShouldBeTrue();
        approved.IsSuccess.ShouldBeTrue();
        revision.Status.ShouldBe(DocumentLifecycleStatus.Approved);
        document.GetFacts(revision.Id).ShouldNotBeNull().RequiresManualReview.ShouldBeFalse();
        store.Acknowledgements.ShouldHaveSingleItem().DocumentId.ShouldBe(revision.Id);
        store.AuditEntries.ShouldHaveSingleItem().Operation.ShouldBe(DocumentLifecycleOperation.Approve);
    }

    [Fact]
    public async Task Approve_returns_a_conflict_and_defers_rejection_evidence_while_changes_are_unacknowledged()
    {
        // Arrange
        var (store, _, revision) = DocumentManualReviewTestData.CreateStoreWithChangedRevision();
        var approve = new ApproveDocumentCommandHandler(
            store,
            TimeProvider.System,
            new FakeDocumentSourceVersionReader("SOURCE-VERSION-2"));
        var command = new ApproveDocumentCommand(revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await approve.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(
            DocumentErrors.ManualReviewRequired().ErrorDetails.ShouldNotBeNull().Detail);
        revision.Status.ShouldBe(DocumentLifecycleStatus.InReview);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
    }

    [Fact]
    public async Task Acknowledge_defers_rejection_evidence_when_no_changes_await_acknowledgement()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, Now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new AcknowledgeDocumentChangesCommandHandler(store);
        var command = new AcknowledgeDocumentChangesCommand(revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.DocumentId.ShouldBe(revision.Id);
        store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task Acknowledge_defers_redacted_rejection_evidence_for_a_missing_document()
    {
        // Arrange
        var handler = new AcknowledgeDocumentChangesCommandHandler(new FakeDocumentStore());
        var command = new AcknowledgeDocumentChangesCommand(Guid.CreateVersion7(), DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.DocumentNotFound);
        audit.DocumentId.ShouldBeNull();
    }

    [Fact]
    public async Task Acknowledge_requires_an_audit_context_before_any_mutation()
    {
        // Arrange
        var (store, document, revision) = DocumentManualReviewTestData.CreateStoreWithChangedRevision();
        var handler = new AcknowledgeDocumentChangesCommandHandler(store);

        // Act
        var result = await handler.Handle(new AcknowledgeDocumentChangesCommand(revision.Id, null!), CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        document.GetFacts(revision.Id).ShouldNotBeNull().RequiresManualReview.ShouldBeTrue();
    }

    [Fact]
    public async Task Acknowledge_rejects_a_payment_instruction_document()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now, type: DocumentType.PaymentInstructions);
        var revision = document.Latest();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new AcknowledgeDocumentChangesCommandHandler(store);

        // Act
        var result = await handler.Handle(
            new AcknowledgeDocumentChangesCommand(revision.Id, DocumentAuditTestData.CreateContext()),
            CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        store.SaveCount.ShouldBe(0);
    }
}
