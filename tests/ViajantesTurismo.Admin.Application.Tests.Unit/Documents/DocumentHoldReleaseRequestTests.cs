using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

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

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void A_request_rejects_an_empty_request_hold_or_lineage_ID(bool emptyRequest, bool emptyHold, bool emptyLineage)
    {
        // Arrange
        var id = emptyRequest ? Guid.Empty : Guid.CreateVersion7();
        var holdId = emptyHold ? Guid.Empty : Guid.CreateVersion7();
        var lineageId = emptyLineage ? Guid.Empty : Guid.CreateVersion7();

        // Act
        var result = DocumentHoldReleaseRequest.Request(id, holdId, lineageId, "admin-0001", "reason.closed", Now, Sole);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void A_request_rejects_an_unset_or_non_UTC_instant()
    {
        // Arrange
        var local = new DateTimeOffset(2026, 11, 28, 9, 0, 0, TimeSpan.FromHours(-3));

        // Act
        var unset = DocumentHoldReleaseRequest.Request(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), "admin-0001", "reason.closed", default, Sole);
        var offset = DocumentHoldReleaseRequest.Request(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), "admin-0001", "reason.closed", local, Sole);

        // Assert
        unset.Status.ShouldBe(ResultStatus.Invalid);
        offset.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Theory]
    [InlineData("reason.case_closed:2026-11", true)]
    [InlineData("reason closed", false)]
    [InlineData("reason\u00e9closed", false)]
    [InlineData(null, false)]
    public void A_reason_code_is_an_opaque_ascii_code(string? reasonCode, bool expected)
    {
        // Arrange
        var code = reasonCode;

        // Act
        var valid = DocumentHoldReleaseRequest.IsValidReasonCode(code);

        // Assert
        valid.ShouldBe(expected);
    }

    [Fact]
    public void A_reason_code_may_use_the_whole_length_limit_but_not_more()
    {
        // Arrange
        var longest = new string('r', DocumentHoldReleaseRequest.MaxReasonCodeLength);
        var tooLong = longest + "r";

        // Act
        var accepted = DocumentHoldReleaseRequest.IsValidReasonCode(longest);
        var rejected = DocumentHoldReleaseRequest.IsValidReasonCode(tooLong);

        // Assert
        accepted.ShouldBeTrue();
        rejected.ShouldBeFalse();
    }

    [Fact]
    public void An_approval_must_name_a_valid_approver_at_a_UTC_instant_not_before_the_request()
    {
        // Arrange
        var release = DocumentHoldReleaseRequest.Request(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), "admin-0001", "reason.closed", Now, TwoStaff).Value;

        // Act
        var blank = release.Approve(" ", Now.AddMinutes(1), TwoStaff);
        var control = release.Approve("admin\u00010002", Now.AddMinutes(1), TwoStaff);
        var earlier = release.Approve("admin-0002", Now.AddMinutes(-1), TwoStaff);
        var local = release.Approve("admin-0002", Now.AddMinutes(1).ToOffset(TimeSpan.FromHours(1)), TwoStaff);

        // Assert
        blank.Status.ShouldBe(ResultStatus.Invalid);
        control.Status.ShouldBe(ResultStatus.Invalid);
        earlier.Status.ShouldBe(ResultStatus.Invalid);
        local.Status.ShouldBe(ResultStatus.Invalid);
        release.IsPending.ShouldBeTrue();
        release.ApprovedBy.ShouldBeNull();
        release.ApprovalActiveStaffCount.ShouldBeNull();
    }

    [Fact]
    public void A_release_request_raises_no_domain_events_because_the_handlers_write_its_audit()
    {
        // Arrange
        var release = DocumentHoldReleaseRequest.Request(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), "admin-0001", "reason.closed", Now, TwoStaff).Value;
        _ = release.Approve("admin-0002", Now.AddMinutes(1), TwoStaff);

        // Act
        release.ClearDomainEvents();
        var events = release.GetDomainEvents();

        // Assert
        events.ShouldBeEmpty();
        release.ApprovedBy.ShouldBe("admin-0002");
    }
}
