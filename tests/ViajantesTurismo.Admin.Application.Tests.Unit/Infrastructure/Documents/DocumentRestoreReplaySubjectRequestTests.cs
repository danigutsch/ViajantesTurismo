using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Privacy;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.Documents;

[TestFocus(TestFocus.CoreBehavior)]
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentRestoreReplaySubjectRequestTests
{
    private static readonly DateTimeOffset Now = DocumentRestoreReplayTargetScenario.Now;

    [Fact]
    public async Task A_recorded_opening_and_the_changes_after_it_restore_a_case_the_restore_lacks_in_one_run()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var opening = SubjectRequestRecordedChangeTestData.Opening(SubjectRequestKind.Erasure) with
        {
            OccurredAt = Now
        };
        var verification = opening with
        {
            Action = SubjectRequestAction.IdentityVerified,
            OccurredAt = Now.AddMinutes(1),
            VerificationMethod = IdentityVerificationMethod.KnownContactChannel
        };
        var request = opening with
        {
            Action = SubjectRequestAction.ErasureRequested,
            OccurredAt = Now.AddMinutes(2),
            ActiveStaffCount = 2
        };

        // Act
        var opened = await scenario.Target.RestoreSubjectRequestChange(opening, ct);
        var verified = await scenario.Target.RestoreSubjectRequestChange(verification, ct);
        var requested = await scenario.Target.RestoreSubjectRequestChange(request, ct);
        var stored = await scenario.SaveAndReadCase(opening.CaseId, ct);

        // Assert
        (opened, verified, requested).ShouldBe((DocumentReplayOutcome.Applied, DocumentReplayOutcome.Applied, DocumentReplayOutcome.Applied));
        var subjectCase = stored.ShouldNotBeNull();
        (subjectCase.Status, subjectCase.SubjectCustomerId, subjectCase.ErasureRequestedAt, subjectCase.ErasureRequestActiveStaffCount)
            .ShouldBe((SubjectRequestStatus.AwaitingErasureApproval, opening.SubjectCustomerId, Now.AddMinutes(2), 2));
        subjectCase.CaseReference.ShouldBe(SubjectRequestCase.RestoredCaseReference(opening.CaseId));
    }

    [Fact]
    public async Task A_change_the_restored_case_already_shows_is_already_applied()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var opening = SubjectRequestRecordedChangeTestData.Opening(SubjectRequestKind.Access);
        var verification = opening with
        {
            Action = SubjectRequestAction.IdentityVerified,
            VerificationMethod = IdentityVerificationMethod.KnownContactChannel
        };
        var opened = await scenario.Target.RestoreSubjectRequestChange(opening, ct);
        var verified = await scenario.Target.RestoreSubjectRequestChange(verification, ct);
        _ = await scenario.SaveAndReadCase(opening.CaseId, ct);

        // Act
        var openedAgain = await scenario.Target.RestoreSubjectRequestChange(opening, ct);
        var verifiedAgain = await scenario.Target.RestoreSubjectRequestChange(verification, ct);

        // Assert
        opened.ShouldBe(DocumentReplayOutcome.Applied);
        verified.ShouldBe(DocumentReplayOutcome.Applied);
        openedAgain.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        verifiedAgain.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
    }

    [Fact]
    public async Task A_change_of_a_case_the_restore_lacks_or_that_is_not_ready_for_it_contradicts_the_history()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var opening = SubjectRequestRecordedChangeTestData.Opening(SubjectRequestKind.Erasure);
        var request = opening with
        {
            Action = SubjectRequestAction.ErasureRequested,
            ActiveStaffCount = 1
        };

        // Act
        var withoutCase = await scenario.Target.RestoreSubjectRequestChange(request, ct);
        var opened = await scenario.Target.RestoreSubjectRequestChange(opening, ct);
        var beforeVerification = await scenario.Target.RestoreSubjectRequestChange(request, ct);

        // Assert
        withoutCase.ShouldBe(DocumentReplayOutcome.Missing);
        opened.ShouldBe(DocumentReplayOutcome.Applied);
        beforeVerification.ShouldBe(DocumentReplayOutcome.Missing);
    }

    [Fact]
    public async Task A_recorded_opening_that_cannot_open_a_case_is_refused()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var opening = SubjectRequestRecordedChangeTestData.Opening(SubjectRequestKind.Erasure) with
        {
            ActorId = " "
        };
        Func<Task> restore = () => scenario.Target.RestoreSubjectRequestChange(opening, TestContext.Current.CancellationToken);

        // Act
        var exception = await restore.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("A replayed data-subject request case could not be opened.");
    }
}
