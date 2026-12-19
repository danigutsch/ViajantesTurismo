using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentRestoreReplayPlanTests
{
    private static readonly DateTimeOffset BackupPoint = new(2026, 11, 29, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid LineageId = Guid.CreateVersion7();

    [Fact]
    public void Watermark_advance_records_a_settled_point_and_its_recorder()
    {
        // Arrange
        var recordedAt = BackupPoint.AddHours(2);
        var completeThrough = recordedAt - DocumentDispositionLimits.WatermarkSettlingPeriod;

        // Act
        var result = DocumentDispositionWatermark.Advance(completeThrough, null, "system:history-export", recordedAt);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var watermark = result.Value;
        (watermark.CompleteThrough, watermark.RecordedBy, watermark.RecordedAt)
            .ShouldBe((completeThrough, "system:history-export", recordedAt));
        watermark.Covers(completeThrough).ShouldBeTrue();
        watermark.Covers(completeThrough.AddTicks(1)).ShouldBeFalse();
    }

    [Fact]
    public void Watermark_advance_rejects_an_unsettled_point_a_regression_and_invalid_input()
    {
        // Arrange
        var recordedAt = BackupPoint.AddHours(2);
        var previous = DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1));

        // Act
        var unsettled = DocumentDispositionWatermark.Advance(
            recordedAt - DocumentDispositionLimits.WatermarkSettlingPeriod + TimeSpan.FromSeconds(1), null, "system:history-export", recordedAt);
        var regressed = DocumentDispositionWatermark.Advance(BackupPoint, previous, "system:history-export", recordedAt);
        var blankActor = DocumentDispositionWatermark.Advance(BackupPoint, null, " ", recordedAt);
        var local = DocumentDispositionWatermark.Advance(BackupPoint.ToOffset(TimeSpan.FromHours(-3)), null, "system:history-export", recordedAt);

        // Assert
        unsettled.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["completeThrough"]);
        regressed.Status.ShouldBe(ResultStatus.Conflict);
        blankActor.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["recordedBy"]);
        local.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["completeThrough"]);
    }

    [Fact]
    public void Watermark_supersedes_only_an_absent_or_earlier_watermark()
    {
        // Arrange
        var earlier = DocumentDispositionTestData.Watermark(BackupPoint);
        var later = DocumentDispositionTestData.Watermark(BackupPoint.AddMinutes(30));

        // Act
        // Assert
        later.Supersedes(null).ShouldBeTrue();
        later.Supersedes(earlier).ShouldBeTrue();
        earlier.Supersedes(later).ShouldBeFalse();
        later.Supersedes(later).ShouldBeFalse();
    }

    [Fact]
    public void Create_refuses_history_without_a_completeness_watermark()
    {
        // Arrange
        var snapshot = new DocumentDispositionHistorySnapshot(DocumentDispositionHistorySnapshot.StartFor(BackupPoint), [], null);

        // Act
        var result = DocumentRestoreReplayPlan.Create(BackupPoint, snapshot, DocumentDispositionTestData.Restored());

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(DocumentDispositionHistoryErrors.WatermarkMissing().ErrorDetails!.Detail);
    }

    [Fact]
    public void Create_refuses_a_watermark_that_does_not_cover_the_backup_point()
    {
        // Arrange
        var snapshot = DocumentDispositionTestData.Snapshot(BackupPoint, DocumentDispositionTestData.Watermark(BackupPoint.AddTicks(-1)));

        // Act
        var result = DocumentRestoreReplayPlan.Create(BackupPoint, snapshot, DocumentDispositionTestData.Restored());

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(
            DocumentDispositionHistoryErrors.WatermarkDoesNotCoverBackupPoint().ErrorDetails!.Detail);
    }

    [Fact]
    public void Create_refuses_a_restore_that_holds_history_the_authoritative_copy_lacks()
    {
        // Arrange
        var snapshot = DocumentDispositionTestData.Snapshot(BackupPoint, DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1)));
        var restored = new DocumentRestoredHistory(new HashSet<Guid>(), BackupPoint.AddMinutes(5), 1, null);

        // Act
        var result = DocumentRestoreReplayPlan.Create(BackupPoint, snapshot, restored);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(
            DocumentDispositionHistoryErrors.RestoredHistoryUnknownToAuthority().ErrorDetails!.Detail);
    }

    [Fact]
    public void Create_refuses_a_snapshot_that_starts_inside_the_settling_window_before_the_backup_point()
    {
        // Arrange
        var snapshot = new DocumentDispositionHistorySnapshot(BackupPoint, [], DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1)));

        // Act
        var result = DocumentRestoreReplayPlan.Create(BackupPoint, snapshot, DocumentDispositionTestData.Restored());

        // Assert
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["since"]);
    }

    [Fact]
    public void Create_requires_the_snapshot_to_reach_back_before_the_newest_entry_the_restore_holds()
    {
        // Arrange
        var snapshot = DocumentDispositionTestData.Snapshot(BackupPoint, DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1)));
        var restored = DocumentDispositionTestData.Restored(BackupPoint.AddHours(-2));
        var reaching = snapshot with
        {
            Since = DocumentDispositionHistorySnapshot.StartFor(BackupPoint.AddHours(-2)),
        };

        // Act
        var refused = DocumentRestoreReplayPlan.Create(BackupPoint, snapshot, restored);
        var accepted = DocumentRestoreReplayPlan.Create(BackupPoint, reaching, restored);

        // Assert
        refused.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["since"]);
        accepted.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Create_orders_missing_covered_entries_and_flags_the_ones_beyond_the_watermark()
    {
        // Arrange
        var present = DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddMinutes(-5));
        var lateCommit = DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddMinutes(-1));
        var second = DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddMinutes(20));
        var first = DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddMinutes(10));
        var atWatermark = DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddMinutes(30));
        var beyond = DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddMinutes(31));
        var watermark = DocumentDispositionTestData.Watermark(BackupPoint.AddMinutes(30));
        var snapshot = new DocumentDispositionHistorySnapshot(
            DocumentDispositionHistorySnapshot.StartFor(present.OccurredAt), [present, second, beyond, first, lateCommit, atWatermark], watermark);
        var restored = DocumentDispositionTestData.Restored(BackupPoint.AddMinutes(-5), present.Id);

        // Act
        var result = DocumentRestoreReplayPlan.Create(BackupPoint, snapshot, restored);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var plan = result.Value;
        plan.Pending.Select(entry => entry.Id).ShouldBe([lateCommit.Id, first.Id, second.Id, atWatermark.Id]);
        plan.AlreadyPresentCount.ShouldBe(1);
        plan.BeyondWatermarkCount.ShouldBe(1);
        plan.Watermark.ShouldBeSameAs(watermark);
        plan.ShouldCopyWatermark.ShouldBeTrue();
    }

    [Fact]
    public void Create_replays_a_release_request_before_the_release_that_decides_it_at_the_same_instant()
    {
        // Arrange
        var holdId = Guid.CreateVersion7();
        var at = BackupPoint.AddMinutes(10);
        var proposal = new DocumentHoldReleaseProposal(Guid.CreateVersion7(), holdId, LineageId, "actor-0001", "reason.case-closed", at, 1);
        var released = DocumentDispositionEntry.HoldReleased(holdId, LineageId, "actor-0001", "reason.case-closed", at, proposal.RequestId, 1).Value;
        var proposed = DocumentDispositionEntry.HoldReleaseProposed(proposal).Value;
        var removal = DocumentDispositionTestData.Removal(LineageId, at);
        var watermark = DocumentDispositionTestData.Watermark(BackupPoint.AddMinutes(30));
        var snapshot = DocumentDispositionTestData.Snapshot(BackupPoint, watermark, removal, released, proposed);

        // Act
        var plan = DocumentRestoreReplayPlan.Create(BackupPoint, snapshot, DocumentDispositionTestData.Restored()).Value;

        // Assert
        plan.Pending.Select(entry => entry.Id).ShouldBe([proposed.Id, released.Id, removal.Id]);
    }

    [Fact]
    public void Create_does_not_copy_a_watermark_the_restore_already_holds()
    {
        // Arrange
        var watermark = DocumentDispositionTestData.Watermark(BackupPoint.AddMinutes(30));
        var restored = new DocumentRestoredHistory(new HashSet<Guid>(), null, 0, DocumentDispositionTestData.Watermark(BackupPoint.AddMinutes(30)));

        // Act
        var plan = DocumentRestoreReplayPlan.Create(BackupPoint, DocumentDispositionTestData.Snapshot(BackupPoint, watermark), restored).Value;

        // Assert
        plan.Pending.ShouldBeEmpty();
        plan.ShouldCopyWatermark.ShouldBeFalse();
    }
}
