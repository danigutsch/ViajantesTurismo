using SharedKernel.DispositionHold;
using SharedKernel.Mediator.Transactions;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents.Holds;

public sealed class DocumentHoldReleaseApprovalRejectionTests
{
    [Fact]
    public void An_approval_serializes_on_the_same_lock_as_the_release_request_of_its_hold()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var holdId = Guid.CreateVersion7();

        // Act
        var approval = harness.CreateApproveReleaseCommand(holdId, DocumentHoldHarness.SecondActorId);
        var request = harness.CreateReleaseCommand(holdId);

        // Assert
        approval.AuditOperation.ShouldBe(DocumentAuditOperation.ReleaseHold);
        ((ITransactionLockDeclaration)approval).TransactionLocks
            .ShouldBe(((ITransactionLockDeclaration)request).TransactionLocks);
        ((ITransactionLockDeclaration)approval).TransactionLocks.ShouldHaveSingleItem().ShouldBe($"admin:document-hold-release:{holdId:N}");
    }

    [Fact]
    public async Task Approving_without_an_audit_context_is_refused_before_any_read()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var command = new ApproveDocumentHoldReleaseCommand(harness.DocumentId, Guid.CreateVersion7(), null!);

        // Act
        var result = await harness.ApproveRelease.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        command.TakeRejectionAudit().ShouldBeNull();
        harness.AuditStore.Records.ShouldBeEmpty();
    }

    [Fact]
    public async Task Approving_an_empty_hold_ID_is_invalid_without_staging_audit_evidence()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var command = harness.CreateApproveReleaseCommand(Guid.Empty, DocumentHoldHarness.SecondActorId);

        // Act
        var result = await harness.ApproveRelease.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        command.TakeRejectionAudit().ShouldBeNull();
    }

    [Fact]
    public async Task Approving_for_an_unknown_document_is_not_found_and_audits_no_document()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var holdId = Guid.CreateVersion7();
        var command = new ApproveDocumentHoldReleaseCommand(Guid.CreateVersion7(), holdId, DocumentHoldHarness.CreateAuditContext(DocumentHoldHarness.SecondActorId));

        // Act
        var result = await harness.ApproveRelease.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.DocumentNotFound);
        audit.DocumentId.ShouldBeNull();
        audit.DocumentLineageId.ShouldBeNull();
        audit.HoldId.ShouldBe(holdId);
    }

    [Fact]
    public async Task Approving_a_hold_of_another_lineage_is_not_found()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        var otherDocument = Guid.CreateVersion7();
        harness.Query.LineageByDocument[otherDocument] = Guid.CreateVersion7();
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);
        var command = new ApproveDocumentHoldReleaseCommand(otherDocument, placed.Value.Id, DocumentHoldHarness.CreateAuditContext(DocumentHoldHarness.SecondActorId));

        // Act
        var result = await harness.ApproveRelease.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.HoldNotFound);
        harness.Store.Holds.ShouldHaveSingleItem().IsReleased.ShouldBeFalse();
    }

    [Fact]
    public async Task Approving_a_released_hold_is_a_state_conflict()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);
        _ = await harness.Release.Handle(harness.CreateReleaseCommand(placed.Value.Id), ct);
        var command = harness.CreateApproveReleaseCommand(placed.Value.Id, DocumentHoldHarness.SecondActorId);

        // Act
        var result = await harness.ApproveRelease.Handle(command, ct);

        // Assert
        result.ShouldBe(DocumentHoldErrors.HoldAlreadyReleased().ConvertError<Hold>());
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.HoldBasis.ShouldBe(nameof(HoldBasis.LegalClaim));
        harness.Store.Holds.ShouldHaveSingleItem().ReleasedBy.ShouldBe(DocumentHoldHarness.ActorId);
    }

    [Fact]
    public async Task An_approval_dated_before_the_request_is_a_validation_rejection_and_keeps_the_hold()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        harness.AddActiveStaff(DocumentHoldHarness.ActorId, DocumentHoldHarness.SecondActorId);
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);
        _ = await harness.Release.Handle(harness.CreateReleaseCommand(placed.Value.Id), ct);
        harness.Clock.CurrentInstant = harness.Now.AddMinutes(-5);
        var command = harness.CreateApproveReleaseCommand(placed.Value.Id, DocumentHoldHarness.SecondActorId);

        // Act
        var result = await harness.ApproveRelease.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
        harness.Store.Holds.ShouldHaveSingleItem().IsReleased.ShouldBeFalse();
        harness.Releases.Requests.ShouldHaveSingleItem().IsPending.ShouldBeTrue();
    }

    [Fact]
    public async Task A_release_request_with_an_invalid_reason_code_is_rejected_without_a_pending_request()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        harness.AddActiveStaff(DocumentHoldHarness.ActorId, DocumentHoldHarness.SecondActorId);
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);
        var command = new ReleaseDocumentHoldCommand(harness.DocumentId, placed.Value.Id, Guid.CreateVersion7(), "reason closed", DocumentHoldHarness.CreateAuditContext(DocumentHoldHarness.ActorId));

        // Act
        var result = await harness.Release.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
        harness.Releases.Requests.ShouldBeEmpty();
        harness.Store.Holds.ShouldHaveSingleItem().IsReleased.ShouldBeFalse();
    }
}
