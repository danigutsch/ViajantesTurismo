using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

public sealed class DocumentHoldReleaseRequestRestoreTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
    private static readonly ActiveStaff Sole = ActiveStaff.Of(["admin-0001"]);
    private static readonly ActiveStaff TwoStaff = ActiveStaff.Of(["admin-0001", "admin-0002"]);

    [Fact]
    public void A_request_describes_itself_as_the_proposal_that_restores_it()
    {
        // Arrange
        var requestId = Guid.CreateVersion7();
        var holdId = Guid.CreateVersion7();
        var lineageId = Guid.CreateVersion7();
        var request = DocumentHoldReleaseRequest.Request(requestId, holdId, lineageId, "admin-0001", "reason.closed", Now, TwoStaff).Value;

        // Act
        var proposal = request.ToProposal();

        // Assert
        proposal.ShouldBe(new DocumentHoldReleaseProposal(requestId, holdId, lineageId, "admin-0001", "reason.closed", Now, 2));
    }

    [Fact]
    public void A_restored_request_is_pending_with_its_recorded_staff_count_even_when_a_sole_admin_proposed_it()
    {
        // Arrange
        var proposal = DocumentDispositionTestData.Proposal(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Now, 1);

        // Act
        var restored = DocumentHoldReleaseRequest.RestorePending(proposal);

        // Assert
        restored.IsSuccess.ShouldBeTrue();
        var request = restored.Value;
        request.IsPending.ShouldBeTrue();
        request.ToProposal().ShouldBe(proposal);
        request.ApprovedBy.ShouldBeNull();
        request.ApprovalActiveStaffCount.ShouldBeNull();
    }

    [Fact]
    public void Restoring_a_request_rejects_empty_identifiers_an_invalid_actor_time_staff_count_or_reason()
    {
        // Arrange
        var proposal = DocumentDispositionTestData.Proposal(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Now, 1);

        // Act
        Result[] results =
        [
            DocumentHoldReleaseRequest.RestorePending(proposal with { RequestId = Guid.Empty }).ConvertError(),
            DocumentHoldReleaseRequest.RestorePending(proposal with { HoldId = Guid.Empty }).ConvertError(),
            DocumentHoldReleaseRequest.RestorePending(proposal with { DocumentLineageId = Guid.Empty }).ConvertError(),
            DocumentHoldReleaseRequest.RestorePending(proposal with { ProposedBy = " " }).ConvertError(),
            DocumentHoldReleaseRequest.RestorePending(proposal with { ProposedAt = Now.ToOffset(TimeSpan.FromHours(1)) }).ConvertError(),
            DocumentHoldReleaseRequest.RestorePending(proposal with { ActiveStaffCount = -1 }).ConvertError(),
            DocumentHoldReleaseRequest.RestorePending(proposal with { ReasonCode = "not a code" }).ConvertError(),
        ];

        // Assert
        results.Select(result => result.Status).ShouldBe(Enumerable.Repeat(ResultStatus.Invalid, results.Length));
    }

    [Fact]
    public void A_restored_approval_is_recorded_as_the_source_decided_it_without_evaluating_the_staffing_rule_again()
    {
        // Arrange
        var request = DocumentHoldReleaseRequest.RestorePending(DocumentDispositionTestData.Proposal(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Now, 2)).Value;

        // Act
        var approved = request.RestoreApproval("admin-0001", Now.AddMinutes(5), 2);
        var again = request.RestoreApproval("admin-0002", Now.AddMinutes(6), 2);

        // Assert
        approved.IsSuccess.ShouldBeTrue();
        again.ShouldBe(DocumentHoldReleaseErrors.AlreadyDecided());
        request.IsPending.ShouldBeFalse();
        (request.ApprovedBy, request.ApprovedAt, request.ApprovalActiveStaffCount).ShouldBe(("admin-0001", Now.AddMinutes(5), 2));
    }

    [Fact]
    public void A_restored_approval_rejects_an_invalid_actor_time_or_staff_count_and_keeps_the_request_pending()
    {
        // Arrange
        var request = DocumentHoldReleaseRequest.RestorePending(DocumentDispositionTestData.Proposal(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Now, 1)).Value;

        // Act
        Result[] results =
        [
            request.RestoreApproval(" ", Now.AddMinutes(1), 1),
            request.RestoreApproval("admin-0001", Now.AddMinutes(-1), 1),
            request.RestoreApproval("admin-0001", Now.AddMinutes(1).ToOffset(TimeSpan.FromHours(1)), 1),
            request.RestoreApproval("admin-0001", Now.AddMinutes(1), -1),
        ];

        // Assert
        results.Select(result => result.Status).ShouldBe(Enumerable.Repeat(ResultStatus.Invalid, results.Length));
        request.IsPending.ShouldBeTrue();
    }

    [Fact]
    public void A_sole_admin_request_restores_to_the_same_decided_request_through_its_proposal_and_approval()
    {
        // Arrange
        var source = DocumentHoldReleaseRequest.Request(
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), "admin-0001", "reason.closed", Now, Sole).Value;

        // Act
        var restored = DocumentHoldReleaseRequest.RestorePending(source.ToProposal()).Value;
        var approved = restored.RestoreApproval(source.ApprovedBy!, source.ApprovedAt!.Value, source.ApprovalActiveStaffCount!.Value);

        // Assert
        approved.IsSuccess.ShouldBeTrue();
        restored.ToProposal().ShouldBe(source.ToProposal());
        (restored.ApprovedBy, restored.ApprovedAt, restored.ApprovalActiveStaffCount)
            .ShouldBe((source.ApprovedBy, source.ApprovedAt, source.ApprovalActiveStaffCount));
    }
}
