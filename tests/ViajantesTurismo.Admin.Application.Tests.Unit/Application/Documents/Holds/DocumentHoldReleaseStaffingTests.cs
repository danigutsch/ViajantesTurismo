using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Domain.Documents;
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
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);

        // Act
        var released = await harness.Release.Handle(harness.CreateReleaseCommand(placed.Value.Id), ct);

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
    public async Task With_two_active_members_a_release_is_proposed_and_the_hold_stays_in_effect()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        harness.AddActiveStaff(DocumentHoldHarness.ActorId, DocumentHoldHarness.SecondActorId);
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);

        // Act
        var proposed = await harness.Release.Handle(harness.CreateReleaseCommand(placed.Value.Id), ct);
        var read = await harness.Get.Handle(new GetDocumentHoldQuery(harness.DocumentId, placed.Value.Id), ct);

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
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        harness.AddActiveStaff(DocumentHoldHarness.ActorId, DocumentHoldHarness.SecondActorId);
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);
        _ = await harness.Release.Handle(harness.CreateReleaseCommand(placed.Value.Id), ct);
        var command = harness.CreateApproveReleaseCommand(placed.Value.Id, DocumentHoldHarness.ActorId);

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
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        harness.AddActiveStaff(DocumentHoldHarness.ActorId, DocumentHoldHarness.SecondActorId);
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);
        _ = await harness.Release.Handle(harness.CreateReleaseCommand(placed.Value.Id), ct);

        // Act
        var result = await harness.ApproveRelease.Handle(harness.CreateApproveReleaseCommand(placed.Value.Id, DocumentHoldHarness.SecondActorId), ct);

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
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        harness.AddActiveStaff(DocumentHoldHarness.ActorId, DocumentHoldHarness.SecondActorId);
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);
        _ = await harness.Release.Handle(harness.CreateReleaseCommand(placed.Value.Id), ct);

        // Act
        var result = await harness.ApproveRelease.Handle(harness.CreateApproveReleaseCommand(placed.Value.Id, "former-0003"), ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        harness.Store.Holds.ShouldHaveSingleItem().IsReleased.ShouldBeFalse();
    }

    [Fact]
    public async Task Approving_without_a_pending_request_is_a_conflict_and_a_second_request_is_rejected()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var ct = TestContext.Current.CancellationToken;
        harness.AddActiveStaff(DocumentHoldHarness.ActorId, DocumentHoldHarness.SecondActorId);
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);
        var approveFirst = await harness.ApproveRelease.Handle(harness.CreateApproveReleaseCommand(placed.Value.Id, DocumentHoldHarness.SecondActorId), ct);
        _ = await harness.Release.Handle(harness.CreateReleaseCommand(placed.Value.Id), ct);

        // Act
        var second = await harness.Release.Handle(harness.CreateReleaseCommand(placed.Value.Id, DocumentHoldHarness.SecondActorId), ct);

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
        var placed = await harness.Place.Handle(harness.CreatePlaceCommand(), ct);
        var command = harness.CreateReleaseCommand(placed.Value.Id);
        var first = await harness.Release.Handle(command, ct);

        // Act
        var repeated = await harness.Release.Handle(command, ct);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        harness.Releases.Requests.ShouldHaveSingleItem().Id.ShouldBe(command.RequestId);
        repeated.ErrorDetails.ShouldBe(CreationErrors.AlreadyCreated().ErrorDetails);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
    }
}
