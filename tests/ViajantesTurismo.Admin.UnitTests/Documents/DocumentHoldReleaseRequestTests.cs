using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.UnitTests.Documents;

public sealed class DocumentHoldReleaseRequestTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
    private static readonly ActiveStaff Sole = ActiveStaff.Of(["admin-0001"]);
    private static readonly ActiveStaff TwoStaff = ActiveStaff.Of(["admin-0001", "admin-0002"]);

    [Fact]
    public void A_sole_admin_request_is_approved_at_once_and_records_one_active_member()
    {
        // Arrange
        var holdId = Guid.CreateVersion7();

        // Act
        var request = DocumentHoldReleaseRequest.Request(Guid.CreateVersion7(), holdId, Guid.CreateVersion7(), "admin-0001", "reason.closed", Now, Sole);

        // Assert
        request.IsSuccess.ShouldBeTrue();
        var release = request.Value;
        release.IsPending.ShouldBeFalse();
        release.ApprovedBy.ShouldBe("admin-0001");
        release.RequestActiveStaffCount.ShouldBe(1);
        release.ApprovalActiveStaffCount.ShouldBe(1);
    }

    [Fact]
    public void With_two_active_members_a_request_stays_pending_until_another_member_approves()
    {
        // Arrange
        var release = DocumentHoldReleaseRequest.Request(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), "admin-0001", "reason.closed", Now, TwoStaff).Value;

        // Act
        var self = release.Approve("admin-0001", Now.AddMinutes(1), TwoStaff);
        var other = release.Approve("admin-0002", Now.AddMinutes(2), TwoStaff);

        // Assert
        self.ShouldBe(DocumentHoldReleaseErrors.IndependentApproverRequired());
        other.IsSuccess.ShouldBeTrue();
        release.IsPending.ShouldBeFalse();
        release.ApprovedBy.ShouldBe("admin-0002");
        release.RequestActiveStaffCount.ShouldBe(2);
        release.ApprovalActiveStaffCount.ShouldBe(2);
    }

    [Fact]
    public void A_deactivated_member_cannot_approve_a_release()
    {
        // Arrange
        var release = DocumentHoldReleaseRequest.Request(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), "admin-0001", "reason.closed", Now, TwoStaff).Value;

        // Act
        var result = release.Approve("former-0003", Now.AddMinutes(1), TwoStaff);

        // Assert
        result.ShouldBe(DocumentHoldReleaseErrors.IndependentApproverRequired());
        release.IsPending.ShouldBeTrue();
    }

    [Fact]
    public void A_decided_release_cannot_be_approved_again()
    {
        // Arrange
        var release = DocumentHoldReleaseRequest.Request(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), "admin-0001", "reason.closed", Now, Sole).Value;

        // Act
        var result = release.Approve("admin-0002", Now.AddMinutes(1), TwoStaff);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        release.ApprovedBy.ShouldBe("admin-0001");
    }

    [Theory]
    [InlineData("", "reason.closed")]
    [InlineData("admin-0001", "")]
    [InlineData("admin-0001", "reason\u0001closed")]
    public void A_request_rejects_a_blank_actor_or_an_invalid_reason(string proposer, string reason)
    {
        // Arrange
        var holdId = Guid.CreateVersion7();

        // Act
        var result = DocumentHoldReleaseRequest.Request(Guid.CreateVersion7(), holdId, Guid.CreateVersion7(), proposer, reason, Now, Sole);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
    }
}
