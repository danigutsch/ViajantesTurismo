using SharedKernel.DispositionHold;
using SharedKernel.Mediator.Transactions;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Application.Staff;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents.Holds;

public sealed class DocumentHoldReleaseWithdrawalTests
{
    [Theory]
    [InlineData(DocumentHoldHarness.ActorId)]
    [InlineData(DocumentHoldHarness.SecondActorId)]
    public async Task The_requester_or_another_admin_withdraws_a_pending_release_and_the_hold_stays_in_effect(string actorId)
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        harness.AddActiveStaff(DocumentHoldHarness.ActorId, DocumentHoldHarness.SecondActorId);
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);
        _ = await harness.Release.Handle(harness.CreateReleaseCommand(placed.Value.Id), ct);

        // Act
        var withdrawn = await harness.WithdrawRelease.Handle(harness.CreateWithdrawReleaseCommand(placed.Value.Id, actorId), ct);
        var read = await harness.Get.Handle(new GetDocumentHoldQuery(harness.DocumentId, placed.Value.Id), ct);

        // Assert
        withdrawn.IsSuccess.ShouldBeTrue();
        withdrawn.Value.IsReleased.ShouldBeFalse();
        withdrawn.Value.RestrainsAt(harness.Now).ShouldBeTrue();
        harness.Releases.Requests.ShouldBeEmpty();
        read.Value.PendingRelease.ShouldBeNull();
        var audit = harness.AuditStore.Records[^1];
        audit.Operation.ShouldBe(DocumentAuditOperation.WithdrawHoldRelease);
        audit.Outcome.ShouldBe(DocumentAuditOutcome.Succeeded);
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.ManualHoldReleaseWithdrawal);
        audit.ActorId.ShouldBe(actorId);
        audit.HoldId.ShouldBe(placed.Value.Id);
        harness.History.Entries.Select(entry => entry.Kind).ShouldBe(
        [
            DocumentDispositionKind.HoldPlaced,
            DocumentDispositionKind.HoldReleaseProposed,
            DocumentDispositionKind.HoldReleaseWithdrawn,
        ]);
        var proposal = harness.History.Entries[1];
        var withdrawal = harness.History.Entries[2];
        (withdrawal.TargetId, withdrawal.DocumentLineageId, withdrawal.ActorId, withdrawal.ReleaseRequestId, withdrawal.OccurredAt)
            .ShouldBe((placed.Value.Id, harness.LineageId, actorId, proposal.ReleaseRequestId.ShouldNotBeNull(), harness.Now));
        withdrawal.ReasonCode.ShouldBeNull();
        withdrawal.ActiveStaffCount.ShouldBeNull();
    }

    [Fact]
    public async Task After_the_second_member_left_the_sole_member_withdraws_the_request_and_releases_alone()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        harness.AddActiveStaff(DocumentHoldHarness.ActorId, DocumentHoldHarness.SecondActorId);
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);
        _ = await harness.Release.Handle(harness.CreateReleaseCommand(placed.Value.Id), ct);
        harness.Clock.CurrentInstant += TimeSpan.FromHours(1);
        PendingApprovalStaffingTestData.DeactivateOthers(harness.StaffStore, DocumentHoldHarness.ActorId, harness.Clock.GetUtcNow());
        harness.Clock.CurrentInstant += TimeSpan.FromHours(1);

        // Act
        var withdrawn = await harness.WithdrawRelease.Handle(harness.CreateWithdrawReleaseCommand(placed.Value.Id, DocumentHoldHarness.ActorId), ct);
        var released = await harness.Release.Handle(harness.CreateReleaseCommand(placed.Value.Id), ct);

        // Assert
        withdrawn.IsSuccess.ShouldBeTrue();
        released.IsSuccess.ShouldBeTrue();
        released.Value.IsReleased.ShouldBeTrue();
        var request = harness.Releases.Requests.ShouldHaveSingleItem();
        request.RequestActiveStaffCount.ShouldBe(1);
        request.ApprovedBy.ShouldBe(DocumentHoldHarness.ActorId);
        harness.AuditStore.Records.Select(record => record.Operation).ShouldBe(
        [
            DocumentAuditOperation.PlaceHold,
            DocumentAuditOperation.ProposeHoldRelease,
            DocumentAuditOperation.WithdrawHoldRelease,
            DocumentAuditOperation.ReleaseHold,
        ]);
    }

    [Fact]
    public async Task After_a_withdrawal_with_two_active_members_a_new_request_still_needs_a_second_person()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        harness.AddActiveStaff(DocumentHoldHarness.ActorId, DocumentHoldHarness.SecondActorId);
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);
        _ = await harness.Release.Handle(harness.CreateReleaseCommand(placed.Value.Id), ct);
        _ = await harness.WithdrawRelease.Handle(harness.CreateWithdrawReleaseCommand(placed.Value.Id, DocumentHoldHarness.ActorId), ct);

        // Act
        var requested = await harness.Release.Handle(harness.CreateReleaseCommand(placed.Value.Id), ct);
        var selfApproval = await harness.ApproveRelease.Handle(harness.CreateApproveReleaseCommand(placed.Value.Id, DocumentHoldHarness.ActorId), ct);

        // Assert
        requested.IsSuccess.ShouldBeTrue();
        requested.Value.IsReleased.ShouldBeFalse();
        selfApproval.ShouldBe(DocumentHoldReleaseErrors.IndependentApproverRequired().ConvertError<Hold>());
        harness.Releases.Requests.ShouldHaveSingleItem().IsPending.ShouldBeTrue();
    }

    [Fact]
    public async Task Withdrawing_without_a_pending_request_is_a_state_conflict()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);
        var command = harness.CreateWithdrawReleaseCommand(placed.Value.Id, DocumentHoldHarness.ActorId);

        // Act
        var result = await harness.WithdrawRelease.Handle(command, ct);

        // Assert
        result.ShouldBe(DocumentHoldErrors.NoPendingRelease().ConvertError<Hold>());
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        audit.HoldBasis.ShouldBe(nameof(HoldBasis.LegalClaim));
        harness.AuditStore.Records.ShouldHaveSingleItem().Operation.ShouldBe(DocumentAuditOperation.PlaceHold);
    }

    [Fact]
    public async Task Withdrawing_the_release_of_a_released_hold_is_a_state_conflict()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);
        _ = await harness.Release.Handle(harness.CreateReleaseCommand(placed.Value.Id), ct);
        var command = harness.CreateWithdrawReleaseCommand(placed.Value.Id, DocumentHoldHarness.ActorId);

        // Act
        var result = await harness.WithdrawRelease.Handle(command, ct);

        // Assert
        result.ShouldBe(DocumentHoldErrors.HoldAlreadyReleased().ConvertError<Hold>());
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        harness.Releases.Requests.ShouldHaveSingleItem().IsPending.ShouldBeFalse();
    }

    [Fact]
    public async Task Withdrawing_for_an_unknown_document_is_not_found_and_audits_no_document()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var holdId = Guid.CreateVersion7();
        var command = new WithdrawDocumentHoldReleaseCommand(Guid.CreateVersion7(), holdId, DocumentHoldHarness.CreateAuditContext(DocumentHoldHarness.ActorId));

        // Act
        var result = await harness.WithdrawRelease.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.DocumentNotFound);
        audit.DocumentId.ShouldBeNull();
        audit.HoldId.ShouldBe(holdId);
    }

    [Fact]
    public async Task Withdrawing_the_release_of_a_hold_of_another_lineage_is_not_found_and_keeps_the_request()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        harness.AddActiveStaff(DocumentHoldHarness.ActorId, DocumentHoldHarness.SecondActorId);
        var otherDocument = Guid.CreateVersion7();
        harness.Query.LineageByDocument[otherDocument] = Guid.CreateVersion7();
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);
        _ = await harness.Release.Handle(harness.CreateReleaseCommand(placed.Value.Id), ct);
        var command = new WithdrawDocumentHoldReleaseCommand(otherDocument, placed.Value.Id, DocumentHoldHarness.CreateAuditContext(DocumentHoldHarness.ActorId));

        // Act
        var result = await harness.WithdrawRelease.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.HoldNotFound);
        harness.Releases.Requests.ShouldHaveSingleItem().IsPending.ShouldBeTrue();
    }

    [Fact]
    public async Task A_withdrawal_dated_before_the_request_is_a_validation_rejection_and_keeps_the_request()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        harness.AddActiveStaff(DocumentHoldHarness.ActorId, DocumentHoldHarness.SecondActorId);
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);
        _ = await harness.Release.Handle(harness.CreateReleaseCommand(placed.Value.Id), ct);
        harness.Clock.CurrentInstant = harness.Now.AddMinutes(-5);
        var command = harness.CreateWithdrawReleaseCommand(placed.Value.Id, DocumentHoldHarness.ActorId);

        // Act
        var result = await harness.WithdrawRelease.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
        harness.Releases.Requests.ShouldHaveSingleItem().IsPending.ShouldBeTrue();
    }

    [Fact]
    public async Task Withdrawing_without_an_audit_context_or_with_an_empty_hold_ID_stages_no_audit_evidence()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        var withoutContext = new WithdrawDocumentHoldReleaseCommand(harness.DocumentId, Guid.CreateVersion7(), null!);
        var emptyHold = harness.CreateWithdrawReleaseCommand(Guid.Empty, DocumentHoldHarness.ActorId);

        // Act
        var refused = await harness.WithdrawRelease.Handle(withoutContext, ct);
        var invalid = await harness.WithdrawRelease.Handle(emptyHold, ct);

        // Assert
        refused.IsFailure.ShouldBeTrue();
        invalid.Status.ShouldBe(ResultStatus.Invalid);
        withoutContext.TakeRejectionAudit().ShouldBeNull();
        emptyHold.TakeRejectionAudit().ShouldBeNull();
        harness.AuditStore.Records.ShouldBeEmpty();
    }

    [Fact]
    public void A_withdrawal_serializes_on_the_same_lock_as_the_release_request_of_its_hold()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var holdId = Guid.CreateVersion7();

        // Act
        var withdrawal = harness.CreateWithdrawReleaseCommand(holdId, DocumentHoldHarness.ActorId);
        var request = harness.CreateReleaseCommand(holdId);

        // Assert
        withdrawal.AuditOperation.ShouldBe(DocumentAuditOperation.WithdrawHoldRelease);
        ((ITransactionLockDeclaration)withdrawal).TransactionLocks
            .ShouldBe(((ITransactionLockDeclaration)request).TransactionLocks);
    }
}
