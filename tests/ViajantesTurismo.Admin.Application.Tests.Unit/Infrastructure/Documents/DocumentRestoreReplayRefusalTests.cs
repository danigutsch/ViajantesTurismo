using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.Documents;

/// <summary>Covers the recorded changes that a replay cannot apply because the history holds values the domain refuses.</summary>
[TestFocus(TestFocus.CoreBehavior)]
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentRestoreReplayRefusalTests
{
    [Fact]
    public async Task A_recorded_release_request_without_a_usable_requester_is_refused()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var hold = scenario.AddHold(Guid.CreateVersion7());
        var proposal = DocumentRestoreReplayTargetScenario.ProposalFor(hold) with
        {
            ProposedBy = " "
        };
        Func<Task> restore = () => scenario.Target.RestoreHoldReleaseRequest(proposal, TestContext.Current.CancellationToken);

        // Act
        var exception = await restore.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("A replayed hold release request could not be restored.");
        scenario.TrackedRequests.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_recorded_approval_that_predates_its_request_is_refused()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var hold = scenario.AddHold(Guid.CreateVersion7());
        var proposal = DocumentRestoreReplayTargetScenario.ProposalFor(hold);
        var restoredRequest = await scenario.Target.RestoreHoldReleaseRequest(proposal, ct);
        Func<Task> approve = () => scenario.Target.ApproveHoldReleaseRequest(
            proposal.RequestId, "actor-0002", proposal.ProposedAt.AddMinutes(-1), 2, ct);

        // Act
        var exception = await approve.ShouldThrow<InvalidOperationException>();

        // Assert
        restoredRequest.ShouldBe(DocumentReplayOutcome.Applied);
        exception.Message.ShouldBe("A replayed hold release approval could not be applied.");
        scenario.TrackedRequests.ShouldHaveSingleItem().IsPending.ShouldBeTrue();
    }

    [Fact]
    public async Task A_recorded_anonymization_the_profile_refuses_is_refused()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var customer = scenario.AddCustomer();
        var beforeThePlaceholderBirthDate = new DateTimeOffset(1800, 1, 1, 0, 0, 0, TimeSpan.Zero);
        Func<Task> anonymize = () => scenario.Target.AnonymizeCustomer(customer.Id, beforeThePlaceholderBirthDate, TestContext.Current.CancellationToken);

        // Act
        var exception = await anonymize.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("A replayed customer anonymization could not be applied.");
        customer.IsAnonymized.ShouldBeFalse();
    }

    [Fact]
    public void A_withdrawal_without_a_usable_actor_cannot_form_its_history_entry()
    {
        // Arrange
        var request = DocumentHoldReleaseRequest.RestorePending(new DocumentHoldReleaseProposal(
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), "actor-0001", "reason.case-closed", DocumentRestoreReplayTargetScenario.Now, 2)).Value;
        Action record = () => DocumentDispositionHistoryRecords.Withdrawn(request, " ", DocumentRestoreReplayTargetScenario.Now);

        // Act
        var exception = record.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("A withdrawn hold release request could not form its disposition history entry.");
    }
}
