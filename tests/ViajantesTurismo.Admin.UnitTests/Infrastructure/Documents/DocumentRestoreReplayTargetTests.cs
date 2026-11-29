using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.UnitTests.Documents;

namespace ViajantesTurismo.Admin.UnitTests.Infrastructure.Documents;

[TestFocus(TestFocus.CoreBehavior)]
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentRestoreReplayTargetTests
{
    [Fact]
    public async Task RestoreHold_reports_already_applied_and_adds_nothing_when_the_hold_exists()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var lineageId = Guid.CreateVersion7();
        var hold = scenario.AddHold(lineageId);
        var placement = DocumentDispositionTestData.Placement(hold.Id, lineageId, DocumentRestoreReplayTargetScenario.Now);

        // Act
        var outcome = await scenario.Target.RestoreHold(placement, TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        scenario.TracksAnyHold.ShouldBeFalse();
    }

    [Theory]
    [InlineData("NotABasis")]
    [InlineData("legalclaim")]
    [InlineData("99")]
    public async Task RestoreHold_rejects_a_placement_whose_basis_is_not_a_defined_hold_basis(string basis)
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var placement = DocumentDispositionTestData.Placement(
            Guid.CreateVersion7(), Guid.CreateVersion7(), DocumentRestoreReplayTargetScenario.Now) with
        {
            Basis = basis
        };
        Func<Task> restore = () => scenario.Target.RestoreHold(placement, TestContext.Current.CancellationToken);

        // Act
        var exception = await restore.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldContain("unknown hold basis", StringComparison.Ordinal);
        scenario.TracksAnyHold.ShouldBeFalse();
    }

    [Fact]
    public async Task ReleaseHold_reports_missing_when_the_restore_has_no_such_hold()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();

        // Act
        var outcome = await scenario.Target.ReleaseHold(
            Guid.CreateVersion7(), "actor-0002", "reason.case-closed", DocumentRestoreReplayTargetScenario.Now, TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Missing);
    }

    [Fact]
    public async Task ReleaseHold_releases_an_active_hold_with_the_recorded_actor_reason_and_time()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var hold = scenario.AddHold(Guid.CreateVersion7());
        var releasedAt = DocumentRestoreReplayTargetScenario.Now.AddDays(1);

        // Act
        var outcome = await scenario.Target.ReleaseHold(
            hold.Id, "actor-0002", "reason.case-closed", releasedAt, TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Applied);
        (hold.ReleasedBy, hold.ReleaseReasonCode, hold.ReleasedAt).ShouldBe(("actor-0002", "reason.case-closed", (DateTimeOffset?)releasedAt));
    }

    [Fact]
    public async Task ReleaseHold_reports_already_applied_and_keeps_the_original_release()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var hold = scenario.AddHold(Guid.CreateVersion7());
        var releasedAt = DocumentRestoreReplayTargetScenario.Now.AddDays(1);
        hold.Release("actor-0002", "reason.case-closed", releasedAt);

        // Act
        var outcome = await scenario.Target.ReleaseHold(
            hold.Id, "actor-0003", "reason.other", releasedAt.AddDays(1), TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
        (hold.ReleasedBy, hold.ReleaseReasonCode, hold.ReleasedAt).ShouldBe(("actor-0002", "reason.case-closed", (DateTimeOffset?)releasedAt));
    }

    [Fact]
    public async Task RemoveDraftRevision_reports_already_applied_when_the_revision_is_absent()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();

        // Act
        var outcome = await scenario.Target.RemoveDraftRevision(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.AlreadyApplied);
    }

    [Fact]
    public async Task RemoveDraftRevision_reports_missing_and_keeps_a_finalized_revision()
    {
        // Arrange
        await using var scenario = DocumentRestoreReplayTargetScenario.Create();
        var ct = TestContext.Current.CancellationToken;
        var revisionId = await scenario.AddFinalizedRevision(ct);

        // Act
        var outcome = await scenario.Target.RemoveDraftRevision(revisionId, ct);

        // Assert
        outcome.ShouldBe(DocumentReplayOutcome.Missing);
        var kept = await scenario.HasRevision(revisionId, ct);
        kept.ShouldBeTrue();
    }
}
