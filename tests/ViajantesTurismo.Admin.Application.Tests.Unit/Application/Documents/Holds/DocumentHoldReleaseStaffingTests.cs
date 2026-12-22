using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Staff;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents.Holds;

public sealed class DocumentHoldReleaseStaffingTests
{
    [Fact]
    public async Task A_sole_admin_places_and_releases_a_hold_alone_with_a_reason_and_audit()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        var holdId = await harness.PlaceHold(ct);

        // Act
        var released = await harness.Release.Handle(harness.CreateReleaseCommand(holdId), ct);

        // Assert
        released.IsSuccess.ShouldBeTrue();
        released.Value.IsReleased.ShouldBeTrue();
        released.Value.ReleasedBy.ShouldBe(DocumentHoldHarness.ActorId);
        var request = harness.Releases.Requests.ShouldHaveSingleItem();
        request.ApprovedBy.ShouldBe(DocumentHoldHarness.ActorId);
        request.RequestActiveStaffCount.ShouldBe(1);
        request.ApprovalActiveStaffCount.ShouldBe(1);
        harness.AuditStore.Records.Select(record => record.Operation).ShouldBe([DocumentAuditOperation.PlaceHold, DocumentAuditOperation.ReleaseHold]);
    }

    [Fact]
    public async Task A_sole_admin_with_an_operator_and_a_reader_releases_a_hold_alone_and_the_count_is_one()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        harness.AddActiveStaff(DocumentHoldHarness.ActorId);
        harness.AddActiveMember("operator-0001", StaffRole.Operator);
        harness.AddActiveMember("reader-0001", StaffRole.Reader);
        var holdId = await harness.PlaceHold(ct);

        // Act
        var released = await harness.Release.Handle(harness.CreateReleaseCommand(holdId), ct);

        // Assert
        released.IsSuccess.ShouldBeTrue();
        released.Value.IsReleased.ShouldBeTrue();
        var request = harness.Releases.Requests.ShouldHaveSingleItem();
        request.RequestActiveStaffCount.ShouldBe(1);
        request.ApprovalActiveStaffCount.ShouldBe(1);
    }

    [Fact]
    public async Task With_two_admins_and_an_operator_the_operator_cannot_approve_and_the_other_admin_can()
    {
        // Arrange
        var harness = DocumentHoldHarness.WithTwoAdmins();
        var ct = TestContext.Current.CancellationToken;
        harness.AddActiveMember("operator-0001", StaffRole.Operator);
        var holdId = await harness.PlaceHold(ct);
        await harness.RequestRelease(holdId, ct);
        var byOperator = harness.CreateApproveReleaseCommand(holdId, "operator-0001");
        var bySelf = harness.CreateApproveReleaseCommand(holdId, DocumentHoldHarness.ActorId);

        // Act
        var operatorResult = await harness.ApproveRelease.Handle(byOperator, ct);
        var selfResult = await harness.ApproveRelease.Handle(bySelf, ct);
        var otherAdmin = await harness.ApproveRelease.Handle(harness.CreateApproveReleaseCommand(holdId, DocumentHoldHarness.SecondActorId), ct);

        // Assert
        operatorResult.ShouldBe(DocumentHoldReleaseErrors.IndependentApproverRequired().ConvertError<SharedKernel.DispositionHold.Hold>());
        selfResult.ShouldBe(DocumentHoldReleaseErrors.IndependentApproverRequired().ConvertError<SharedKernel.DispositionHold.Hold>());
        otherAdmin.IsSuccess.ShouldBeTrue();
        harness.Releases.Requests.ShouldHaveSingleItem().ApprovalActiveStaffCount.ShouldBe(2);
    }

    [Fact]
    public async Task With_two_active_members_a_release_is_proposed_and_the_hold_stays_in_effect()
    {
        // Arrange
        var harness = DocumentHoldHarness.WithTwoAdmins();
        var ct = TestContext.Current.CancellationToken;
        var holdId = await harness.PlaceHold(ct);

        // Act
        var proposed = await harness.Release.Handle(harness.CreateReleaseCommand(holdId), ct);
        var read = await harness.Get.Handle(new GetDocumentHoldQuery(harness.DocumentId, holdId), ct);

        // Assert
        proposed.IsSuccess.ShouldBeTrue();
        proposed.Value.IsReleased.ShouldBeFalse();
        proposed.Value.RestrainsAt(harness.Now).ShouldBeTrue();
        harness.Releases.Requests.ShouldHaveSingleItem().IsPending.ShouldBeTrue();
        var audit = harness.AuditStore.Records[^1];
        audit.Operation.ShouldBe(DocumentAuditOperation.ProposeHoldRelease);
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.ManualHoldReleaseProposal);
        var pending = read.Value.PendingRelease.ShouldNotBeNull();
        pending.ProposedBy.ShouldBe(DocumentHoldHarness.ActorId);
        pending.ActiveStaffCount.ShouldBe(2);
    }

    [Fact]
    public async Task With_two_active_members_the_proposer_cannot_approve_their_own_release()
    {
        // Arrange
        var harness = DocumentHoldHarness.WithTwoAdmins();
        var ct = TestContext.Current.CancellationToken;
        var holdId = await harness.PlaceHold(ct);
        await harness.RequestRelease(holdId, ct);
        var command = harness.CreateApproveReleaseCommand(holdId, DocumentHoldHarness.ActorId);

        // Act
        var result = await harness.ApproveRelease.Handle(command, ct);

        // Assert
        result.ShouldBe(DocumentHoldReleaseErrors.IndependentApproverRequired().ConvertError<SharedKernel.DispositionHold.Hold>());
        harness.Store.Holds.ShouldHaveSingleItem().IsReleased.ShouldBeFalse();
        harness.Releases.Requests.ShouldHaveSingleItem().IsPending.ShouldBeTrue();
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.IndependentApprovalRequired);
    }

    [Fact]
    public async Task With_two_active_members_a_different_active_member_approves_and_the_hold_is_released()
    {
        // Arrange
        var harness = DocumentHoldHarness.WithTwoAdmins();
        var ct = TestContext.Current.CancellationToken;
        var holdId = await harness.PlaceHold(ct);
        await harness.RequestRelease(holdId, ct);

        // Act
        var result = await harness.ApproveRelease.Handle(harness.CreateApproveReleaseCommand(holdId, DocumentHoldHarness.SecondActorId), ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var hold = harness.Store.Holds.ShouldHaveSingleItem();
        hold.IsReleased.ShouldBeTrue();
        hold.ReleasedBy.ShouldBe(DocumentHoldHarness.SecondActorId);
        hold.ReleaseReasonCode.ShouldBe("reason.case-closed");
        var request = harness.Releases.Requests.ShouldHaveSingleItem();
        request.ProposedBy.ShouldBe(DocumentHoldHarness.ActorId);
        request.ApprovalActiveStaffCount.ShouldBe(2);
        var audit = harness.AuditStore.Records[^1];
        audit.Operation.ShouldBe(DocumentAuditOperation.ReleaseHold);
        audit.ActorId.ShouldBe(DocumentHoldHarness.SecondActorId);
        DocumentHoldMapper.MapToGetDocumentHoldDto(hold, harness.Now, null).IsRestraining.ShouldBeFalse();
    }

    [Fact]
    public async Task A_deactivated_member_cannot_approve_a_pending_release()
    {
        // Arrange
        var harness = DocumentHoldHarness.WithTwoAdmins();
        var ct = TestContext.Current.CancellationToken;
        var holdId = await harness.PlaceHold(ct);
        await harness.RequestRelease(holdId, ct);

        // Act
        var result = await harness.ApproveRelease.Handle(harness.CreateApproveReleaseCommand(holdId, "former-0003"), ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        harness.Store.Holds.ShouldHaveSingleItem().IsReleased.ShouldBeFalse();
    }

    [Fact]
    public async Task Approving_without_a_pending_request_is_a_conflict_and_a_second_request_is_rejected()
    {
        // Arrange
        var harness = DocumentHoldHarness.WithTwoAdmins();
        var ct = TestContext.Current.CancellationToken;
        var holdId = await harness.PlaceHold(ct);
        var approveFirst = await harness.ApproveRelease.Handle(harness.CreateApproveReleaseCommand(holdId, DocumentHoldHarness.SecondActorId), ct);
        await harness.RequestRelease(holdId, ct);

        // Act
        var second = await harness.Release.Handle(harness.CreateReleaseCommand(holdId, DocumentHoldHarness.SecondActorId), ct);

        // Assert
        approveFirst.Status.ShouldBe(ResultStatus.Conflict);
        second.Status.ShouldBe(ResultStatus.Conflict);
        harness.Releases.Requests.ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Repeating_a_release_request_is_an_audited_already_created_conflict(bool needsSecondPerson)
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        harness.AddActiveStaff(needsSecondPerson ? [DocumentHoldHarness.ActorId, DocumentHoldHarness.SecondActorId] : [DocumentHoldHarness.ActorId]);
        var holdId = await harness.PlaceHold(ct);
        var command = harness.CreateReleaseCommand(holdId);
        var first = await harness.Release.Handle(command, ct);

        // Act
        var repeated = await harness.Release.Handle(command, ct);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        harness.Releases.Requests.ShouldHaveSingleItem().Id.ShouldBe(command.RequestId);
        repeated.ErrorDetails.ShouldBe(CreationResults.AlreadyCreated().ErrorDetails);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
    }
}
