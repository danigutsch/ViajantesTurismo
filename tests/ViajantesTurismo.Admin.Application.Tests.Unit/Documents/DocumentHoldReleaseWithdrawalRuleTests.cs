using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

public sealed class DocumentHoldReleaseWithdrawalRuleTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly ActiveStaff Sole = ActiveStaff.Of(["admin-0001"]);
    private static readonly ActiveStaff TwoStaff = ActiveStaff.Of(["admin-0001", "admin-0002"]);

    [Theory]
    [InlineData("admin-0001")]
    [InlineData("admin-0002")]
    public void A_pending_release_is_withdrawn_by_its_requester_or_by_another_actor(string actorId)
    {
        // Arrange
        var release = DocumentHoldReleaseRequest.Request(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), "admin-0001", "reason.closed", Now, TwoStaff).Value;

        // Act
        var result = release.Withdraw(actorId, Now.AddMinutes(1));

        // Assert
        result.IsSuccess.ShouldBeTrue();
        release.ApprovedBy.ShouldBeNull();
    }

    [Fact]
    public void A_decided_release_cannot_be_withdrawn()
    {
        // Arrange
        var release = DocumentHoldReleaseRequest.Request(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), "admin-0001", "reason.closed", Now, Sole).Value;

        // Act
        var result = release.Withdraw("admin-0001", Now.AddMinutes(1));

        // Assert
        result.ShouldBe(DocumentHoldReleaseErrors.AlreadyDecided());
        release.ApprovedBy.ShouldBe("admin-0001");
    }

    [Fact]
    public void A_withdrawal_must_name_a_valid_actor_at_a_UTC_instant_not_before_the_request()
    {
        // Arrange
        var release = DocumentHoldReleaseRequest.Request(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), "admin-0001", "reason.closed", Now, TwoStaff).Value;

        // Act
        var blank = release.Withdraw(" ", Now.AddMinutes(1));
        var control = release.Withdraw("admin\u00010001", Now.AddMinutes(1));
        var earlier = release.Withdraw("admin-0001", Now.AddMinutes(-1));
        var local = release.Withdraw("admin-0001", Now.AddMinutes(1).ToOffset(TimeSpan.FromHours(1)));

        // Assert
        blank.Status.ShouldBe(ResultStatus.Invalid);
        control.Status.ShouldBe(ResultStatus.Invalid);
        earlier.Status.ShouldBe(ResultStatus.Invalid);
        local.Status.ShouldBe(ResultStatus.Invalid);
    }
}
