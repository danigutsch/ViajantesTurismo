using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.Documents;

[TestFocus(TestFocus.CoreBehavior)]
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentRestoreReplayReleaseRequestTests
{
    [Fact]
    public async Task RestoreHoldReleaseRequest_tracks_the_recorded_request_as_pending_and_a_repeat_changes_nothing()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var proposal = DocumentRestoreReplayTargetScenario.ProposalFor(scenario.AddHold(Guid.CreateVersion7()));
        var ct = TestContext.Current.CancellationToken;

        // Act
        var restored = await scenario.Target.RestoreHoldReleaseRequest(proposal, ct);
        var repeated = await scenario.Target.RestoreHoldReleaseRequest(proposal, ct);

        // Assert
        restored.ShouldBe(DocumentReplayOutcome.Applied);
        repeated.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        var request = scenario.TrackedRequests.ShouldHaveSingleItem();
        request.IsPending.ShouldBeTrue();
        request.ToProposal().ShouldBe(proposal);
    }

    [Fact]
    public async Task RestoreHoldReleaseRequest_reports_missing_for_an_absent_or_released_hold_and_for_a_second_pending_request()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var held = scenario.AddHold(Guid.CreateVersion7());
        var released = scenario.AddHold(Guid.CreateVersion7());
        released.Release("actor-0002", "reason.case-closed", DocumentRestoreReplayTargetScenario.Now.AddMinutes(1));
        var first = DocumentRestoreReplayTargetScenario.ProposalFor(held);
        var ct = TestContext.Current.CancellationToken;
        _ = await scenario.Target.RestoreHoldReleaseRequest(first, ct);

        // Act
        var absentHold = await scenario.Target.RestoreHoldReleaseRequest(first with
        {
            RequestId = Guid.CreateVersion7(),
            HoldId = Guid.CreateVersion7()
        }, ct);
        var releasedHold = await scenario.Target.RestoreHoldReleaseRequest(DocumentRestoreReplayTargetScenario.ProposalFor(released), ct);
        var secondPending = await scenario.Target.RestoreHoldReleaseRequest(first with
        {
            RequestId = Guid.CreateVersion7()
        }, ct);

        // Assert
        absentHold.ShouldBe(DocumentReplayOutcome.Missing);
        releasedHold.ShouldBe(DocumentReplayOutcome.Missing);
        secondPending.ShouldBe(DocumentReplayOutcome.Missing);
        scenario.TrackedRequests.ShouldHaveSingleItem().Id.ShouldBe(first.RequestId);
    }

    [Fact]
    public async Task WithdrawHoldReleaseRequest_drops_a_request_this_replay_restored_so_the_hold_takes_the_next_one()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var first = DocumentRestoreReplayTargetScenario.ProposalFor(scenario.AddHold(Guid.CreateVersion7()));
        var second = first with
        {
            RequestId = Guid.CreateVersion7(),
            ProposedBy = "actor-0002"
        };
        var ct = TestContext.Current.CancellationToken;
        _ = await scenario.Target.RestoreHoldReleaseRequest(first, ct);

        // Act
        var withdrawn = await scenario.Target.WithdrawHoldReleaseRequest(first.RequestId, ct);
        var again = await scenario.Target.WithdrawHoldReleaseRequest(first.RequestId, ct);
        var next = await scenario.Target.RestoreHoldReleaseRequest(second, ct);

        // Assert
        withdrawn.ShouldBe(DocumentReplayOutcome.Applied);
        again.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        next.ShouldBe(DocumentReplayOutcome.Applied);
        scenario.TrackedRequests.ShouldHaveSingleItem().ToProposal().ShouldBe(second);
    }

    [Fact]
    public async Task WithdrawHoldReleaseRequest_reports_missing_for_a_request_the_restore_already_decided()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var proposal = DocumentRestoreReplayTargetScenario.ProposalFor(scenario.AddHold(Guid.CreateVersion7()));
        var ct = TestContext.Current.CancellationToken;
        _ = await scenario.Target.RestoreHoldReleaseRequest(proposal, ct);
        _ = await scenario.Target.ApproveHoldReleaseRequest(proposal.RequestId, "actor-0002", proposal.ProposedAt.AddMinutes(1), 2, ct);

        // Act
        var outcome = await scenario.Target.WithdrawHoldReleaseRequest(proposal.RequestId, ct);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Missing);
        scenario.TrackedRequests.ShouldHaveSingleItem().IsPending.ShouldBeFalse();
    }

    [Fact]
    public async Task ApproveHoldReleaseRequest_decides_a_pending_request_as_recorded_and_leaves_an_absent_or_decided_one()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var proposal = DocumentRestoreReplayTargetScenario.ProposalFor(scenario.AddHold(Guid.CreateVersion7()));
        var approvedAt = proposal.ProposedAt.AddMinutes(5);
        var ct = TestContext.Current.CancellationToken;
        _ = await scenario.Target.RestoreHoldReleaseRequest(proposal, ct);

        // Act
        var approved = await scenario.Target.ApproveHoldReleaseRequest(proposal.RequestId, "actor-0002", approvedAt, 2, ct);
        var repeated = await scenario.Target.ApproveHoldReleaseRequest(proposal.RequestId, "actor-0003", approvedAt.AddMinutes(1), 3, ct);
        var absent = await scenario.Target.ApproveHoldReleaseRequest(Guid.CreateVersion7(), "actor-0002", approvedAt, 2, ct);

        // Assert
        approved.ShouldBe(DocumentReplayOutcome.Applied);
        repeated.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        absent.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        var request = scenario.TrackedRequests.ShouldHaveSingleItem();
        (request.ApprovedBy, request.ApprovedAt, request.ApprovalActiveStaffCount).ShouldBe(("actor-0002", approvedAt, 2));
    }
}
