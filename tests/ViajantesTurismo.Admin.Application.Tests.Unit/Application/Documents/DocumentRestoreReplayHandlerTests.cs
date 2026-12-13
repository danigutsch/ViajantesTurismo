using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentRestoreReplayHandlerTests
{
    private static readonly DateTimeOffset BackupPoint = new(2026, 11, 29, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid LineageId = Guid.CreateVersion7();

    [Fact]
    public async Task Replay_applies_the_missing_entries_in_order_and_copies_them_with_the_watermark()
    {
        // Arrange
        var restored = new FakeDocumentDispositionHistoryStore();
        var target = new RecordingDocumentReplayTarget();
        var unitOfWork = new FakeUnitOfWork();
        var holdId = Guid.CreateVersion7();
        var placed = DocumentDispositionEntry.HoldPlaced(DocumentDispositionTestData.Placement(holdId, LineageId, BackupPoint.AddMinutes(5))).Value;
        var purged = DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddMinutes(1));
        var beyond = DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddHours(2));
        var watermark = DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1));
        var command = new ReplayDocumentDispositionHistoryCommand(
            BackupPoint, DocumentDispositionTestData.Snapshot(BackupPoint, watermark, placed, beyond, purged));
        var handler = new ReplayDocumentDispositionHistoryCommandHandler(restored, target, unitOfWork);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(new DocumentRestoreReplayReport(2, 0, 0, 1, watermark.CompleteThrough));
        target.Calls.ShouldBe([$"remove-audit {purged.TargetId:N}", $"restore-hold {holdId:N}"]);
        restored.Entries.ShouldBe([purged, placed]);
        restored.Watermarks.ShouldBe([watermark]);
        target.DocumentSaves.ShouldBe(1);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task A_repeated_replay_applies_nothing_and_records_nothing_new()
    {
        // Arrange
        var restored = new FakeDocumentDispositionHistoryStore();
        var target = new RecordingDocumentReplayTarget();
        var purged = DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddMinutes(1));
        var watermark = DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1));
        var command = new ReplayDocumentDispositionHistoryCommand(BackupPoint, DocumentDispositionTestData.Snapshot(BackupPoint, watermark, purged));
        var handler = new ReplayDocumentDispositionHistoryCommandHandler(restored, target, new FakeUnitOfWork());
        _ = await handler.Handle(command, TestContext.Current.CancellationToken);
        target.Calls.Clear();

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Value.ShouldBe(new DocumentRestoreReplayReport(0, 0, 1, 0, watermark.CompleteThrough));
        target.Calls.ShouldBeEmpty();
        restored.Entries.ShouldBe([purged]);
        restored.Watermarks.ShouldBe([watermark]);
    }

    [Fact]
    public async Task Replay_refuses_a_snapshot_that_starts_after_the_newest_entry_the_restore_holds()
    {
        // Arrange
        var restored = new FakeDocumentDispositionHistoryStore();
        var older = DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddHours(-2));
        restored.Add(older);
        var target = new RecordingDocumentReplayTarget();
        var watermark = DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1));
        var command = new ReplayDocumentDispositionHistoryCommand(BackupPoint, DocumentDispositionTestData.Snapshot(BackupPoint, watermark));
        var handler = new ReplayDocumentDispositionHistoryCommandHandler(restored, target, new FakeUnitOfWork());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(DocumentDispositionHistoryErrors.SnapshotStartsTooLate().ConvertError<DocumentRestoreReplayReport>());
        target.Calls.ShouldBeEmpty();
        restored.Entries.ShouldBe([older]);
    }

    [Fact]
    public async Task Replay_refuses_an_uncovered_backup_point_without_touching_the_restore()
    {
        // Arrange
        var restored = new FakeDocumentDispositionHistoryStore();
        var target = new RecordingDocumentReplayTarget();
        var unitOfWork = new FakeUnitOfWork();
        var purged = DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddMinutes(-20));
        var watermark = DocumentDispositionTestData.Watermark(BackupPoint.AddMinutes(-10));
        var command = new ReplayDocumentDispositionHistoryCommand(BackupPoint, DocumentDispositionTestData.Snapshot(BackupPoint, watermark, purged));
        var handler = new ReplayDocumentDispositionHistoryCommandHandler(restored, target, unitOfWork);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(DocumentDispositionHistoryErrors.WatermarkDoesNotCoverBackupPoint().ConvertError<DocumentRestoreReplayReport>());
        target.Calls.ShouldBeEmpty();
        restored.Entries.ShouldBeEmpty();
        restored.Watermarks.ShouldBeEmpty();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Replay_stops_and_saves_nothing_when_the_restore_lacks_a_released_hold()
    {
        // Arrange
        var restored = new FakeDocumentDispositionHistoryStore();
        var target = new RecordingDocumentReplayTarget { Outcome = DocumentReplayOutcome.Missing };
        var unitOfWork = new FakeUnitOfWork();
        var released = DocumentDispositionEntry.HoldReleased(Guid.CreateVersion7(), LineageId, "actor-0002", "reason.case-closed", BackupPoint.AddMinutes(1)).Value;
        var watermark = DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1));
        var command = new ReplayDocumentDispositionHistoryCommand(BackupPoint, DocumentDispositionTestData.Snapshot(BackupPoint, watermark, released));
        var handler = new ReplayDocumentDispositionHistoryCommandHandler(restored, target, unitOfWork);

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(DocumentDispositionHistoryErrors.ReplayInconsistent().ConvertError<DocumentRestoreReplayReport>());
        restored.Entries.ShouldBeEmpty();
        target.DocumentSaves.ShouldBe(0);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Replay_counts_changes_the_restore_already_had()
    {
        // Arrange
        var restored = new FakeDocumentDispositionHistoryStore();
        var target = new RecordingDocumentReplayTarget { Outcome = DocumentReplayOutcome.AlreadyApplied };
        var purged = DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddMinutes(1));
        var watermark = DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1));
        var command = new ReplayDocumentDispositionHistoryCommand(BackupPoint, DocumentDispositionTestData.Snapshot(BackupPoint, watermark, purged));
        var handler = new ReplayDocumentDispositionHistoryCommandHandler(restored, target, new FakeUnitOfWork());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Value.ShouldBe(new DocumentRestoreReplayReport(0, 1, 0, 0, watermark.CompleteThrough));
        restored.Entries.ShouldBe([purged]);
    }

    [Fact]
    public async Task Recording_a_watermark_saves_a_settled_point_and_refuses_a_regression()
    {
        // Arrange
        var now = BackupPoint.AddHours(3);
        var history = new FakeDocumentDispositionHistoryStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new RecordDocumentDispositionWatermarkCommandHandler(history, unitOfWork, new FakeTimeProvider(now));
        var ct = TestContext.Current.CancellationToken;

        // Act
        var recorded = await handler.Handle(new RecordDocumentDispositionWatermarkCommand(BackupPoint.AddHours(1), "system:history-export"), ct);
        var regressed = await handler.Handle(new RecordDocumentDispositionWatermarkCommand(BackupPoint, "system:history-export"), ct);

        // Assert
        recorded.IsSuccess.ShouldBeTrue();
        (recorded.Value.CompleteThrough, recorded.Value.RecordedAt).ShouldBe((BackupPoint.AddHours(1), now));
        history.Watermarks.ShouldBe([recorded.Value]);
        regressed.Status.ShouldBe(ResultStatus.Conflict);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handlers_reject_a_missing_command()
    {
        // Arrange
        var history = new FakeDocumentDispositionHistoryStore();
        var replay = new ReplayDocumentDispositionHistoryCommandHandler(history, new RecordingDocumentReplayTarget(), new FakeUnitOfWork());
        var watermark = new RecordDocumentDispositionWatermarkCommandHandler(history, new FakeUnitOfWork(), new FakeTimeProvider(BackupPoint));

        // Act
        Func<Task> replayNull = async () => await replay.Handle(null!, TestContext.Current.CancellationToken);
        Func<Task> watermarkNull = async () => await watermark.Handle(null!, TestContext.Current.CancellationToken);

        // Assert
        await replayNull.ShouldThrow<ArgumentNullException>();
        await watermarkNull.ShouldThrow<ArgumentNullException>();
    }
}
