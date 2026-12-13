using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentDispositionHistoryExportHandlerTests
{
    private static readonly DateTimeOffset BackupPoint = new(2026, 11, 29, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = BackupPoint.AddHours(3);
    private static readonly Guid LineageId = Guid.CreateVersion7();

    [Fact]
    public async Task Export_returns_the_covered_history_and_audits_the_export_without_changing_the_history()
    {
        // Arrange
        var scenario = new DocumentDispositionExportScenario(Now);
        var covered = DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddMinutes(1));
        var beyond = DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddHours(2));
        var watermark = DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1));
        scenario.Source.Add(covered);
        scenario.Source.Add(beyond);
        scenario.Source.Add(watermark);

        // Act
        var result = await scenario.Export(null, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var file = result.Value;
        (file.Format, file.FormatVersion, file.ExportedAt, file.Since, file.EntryCount)
            .ShouldBe((DocumentDispositionHistoryExport.FormatName, 2, Now, DateTimeOffset.UnixEpoch, 1));
        file.Watermark.Id.ShouldBe(watermark.Id);
        file.Entries.ShouldHaveSingleItem().Id.ShouldBe(covered.Id);
        scenario.Source.Entries.Count.ShouldBe(2);
        var audit = scenario.Audits.Records.ShouldHaveSingleItem();
        (audit.Operation, audit.Outcome, audit.ReasonCode, audit.DocumentId)
            .ShouldBe((DocumentAuditOperation.ExportDispositionHistory, DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.None, null));
    }

    [Fact]
    public async Task Export_is_refused_without_a_watermark_or_with_a_start_that_is_not_UTC()
    {
        // Arrange
        var scenario = new DocumentDispositionExportScenario(Now);
        scenario.Source.Add(DocumentDispositionTestData.Removal(LineageId, BackupPoint));
        var unwatermarked = new ExportDocumentDispositionHistoryCommand(null, DocumentAuditTestData.CreateContext());
        var local = new ExportDocumentDispositionHistoryCommand(BackupPoint.ToOffset(TimeSpan.FromHours(-3)), DocumentAuditTestData.CreateContext());

        // Act
        var withoutWatermark = await scenario.Send(unwatermarked, TestContext.Current.CancellationToken);
        var notUtc = await scenario.Send(local, TestContext.Current.CancellationToken);

        // Assert
        withoutWatermark.ShouldBe(DocumentDispositionHistoryErrors.WatermarkMissing().ConvertError<DocumentDispositionHistoryExportDto>());
        notUtc.Status.ShouldBe(ResultStatus.Invalid);
        unwatermarked.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        local.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
        scenario.Audits.Records.ShouldBeEmpty();
    }

    [Fact]
    public async Task Replaying_an_export_applies_what_the_restore_lacks_and_summarizes_it_by_kind()
    {
        // Arrange
        var scenario = new DocumentDispositionExportScenario(Now);
        var holdId = Guid.CreateVersion7();
        var revisionId = Guid.CreateVersion7();
        var placed = DocumentDispositionEntry.HoldPlaced(DocumentDispositionTestData.Placement(holdId, LineageId, BackupPoint.AddMinutes(5))).Value;
        var firstPurge = DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddMinutes(1));
        var secondPurge = DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddMinutes(2));
        var finalized = DocumentDispositionEntry.RevisionFinalized(
            new DocumentFinalizationRecord(revisionId, LineageId, new string('c', 64), BackupPoint.AddMinutes(6))).Value;
        var watermark = DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1));
        foreach (var entry in new[] { placed, firstPurge, secondPurge, finalized })
        {
            scenario.Source.Add(entry);
        }

        scenario.Source.Add(watermark);
        scenario.Target.OutcomeByCall[$"restore-finalization {revisionId:N} {new string('c', 64)}"] = DocumentReplayOutcome.RegenerationRequired;
        scenario.Target.OutcomeByCall[$"remove-audit {secondPurge.TargetId:N}"] = DocumentReplayOutcome.AlreadyApplied;
        var file = (await scenario.Export(null, TestContext.Current.CancellationToken)).Value;

        // Act
        var result = await scenario.Replay(BackupPoint, file, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var summary = result.Value;
        (summary.CompleteThrough, summary.Applied, summary.AlreadyApplied, summary.AlreadyPresent, summary.RegenerationRequired)
            .ShouldBe((watermark.CompleteThrough, 2, 1, 0, 1));
        summary.Kinds.Select(kind => (kind.Kind, kind.Applied, kind.AlreadyApplied, kind.RegenerationRequired)).ShouldBe(
        [
            (nameof(DocumentDispositionKind.AuditRecordPurged), 1, 1, 0),
            (nameof(DocumentDispositionKind.HoldPlaced), 1, 0, 0),
            (nameof(DocumentDispositionKind.RevisionFinalized), 0, 0, 1),
        ]);
        summary.RegenerationLineageIds.ShouldBe([LineageId]);
        scenario.Restored.Entries.Select(entry => entry.Id).ShouldBe([firstPurge.Id, secondPurge.Id, placed.Id, finalized.Id]);
        scenario.Restored.Watermarks.ShouldHaveSingleItem().Id.ShouldBe(watermark.Id);
        var audit = scenario.Audits.Records.Last();
        (audit.Operation, audit.Outcome, audit.ReasonCode, audit.DocumentId)
            .ShouldBe((DocumentAuditOperation.ReplayDispositionHistory, DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualOperation, null));
    }

    [Fact]
    public async Task Replaying_the_same_export_again_changes_nothing()
    {
        // Arrange
        var scenario = new DocumentDispositionExportScenario(Now);
        scenario.Source.Add(DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddMinutes(1)));
        scenario.Source.Add(DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1)));
        var file = (await scenario.Export(null, TestContext.Current.CancellationToken)).Value;
        _ = await scenario.Replay(BackupPoint, file, TestContext.Current.CancellationToken);
        scenario.Target.Calls.Clear();

        // Act
        var result = await scenario.Replay(BackupPoint, file, TestContext.Current.CancellationToken);

        // Assert
        var summary = result.Value;
        (summary.Applied, summary.AlreadyApplied, summary.AlreadyPresent, summary.RegenerationRequired).ShouldBe((0, 0, 1, 0));
        summary.Kinds.ShouldBeEmpty();
        scenario.Target.Calls.ShouldBeEmpty();
        scenario.Restored.Entries.Count.ShouldBe(1);
        scenario.Restored.Watermarks.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Replay_refuses_a_file_that_fails_validation_and_leaves_the_restore_untouched()
    {
        // Arrange
        var scenario = new DocumentDispositionExportScenario(Now);
        scenario.Source.Add(DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddMinutes(1)));
        scenario.Source.Add(DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1)));
        var file = (await scenario.Export(null, TestContext.Current.CancellationToken)).Value;
        var exportAudits = scenario.Audits.Records.Count;
        var tampered = new ReplayDocumentDispositionHistoryExportCommand(
            BackupPoint, file with
            {
                Entries = [file.Entries[0] with { TargetId = Guid.CreateVersion7() }]
            }, DocumentAuditTestData.CreateContext());
        var newer = new ReplayDocumentDispositionHistoryExportCommand(
            BackupPoint, file with
            {
                FormatVersion = file.FormatVersion + 1
            }, DocumentAuditTestData.CreateContext());
        var incomplete = new ReplayDocumentDispositionHistoryExportCommand(
            BackupPoint, file with
            {
                Entries = [null!]
            }, DocumentAuditTestData.CreateContext());

        // Act
        var hashMismatch = await scenario.Send(tampered, TestContext.Current.CancellationToken);
        var unsupported = await scenario.Send(newer, TestContext.Current.CancellationToken);
        var missingEntry = await scenario.Send(incomplete, TestContext.Current.CancellationToken);

        // Assert
        hashMismatch.ShouldBe(DocumentDispositionHistoryErrors.ExportIntegrityFailed().ConvertError<GetDocumentDispositionReplayDto>());
        unsupported.ShouldBe(DocumentDispositionHistoryErrors.ExportFormatUnsupported().ConvertError<GetDocumentDispositionReplayDto>());
        missingEntry.ShouldBe(DocumentDispositionHistoryErrors.ExportInconsistent().ConvertError<GetDocumentDispositionReplayDto>());
        tampered.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
        newer.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
        incomplete.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
        scenario.Target.Calls.ShouldBeEmpty();
        scenario.Restored.Entries.ShouldBeEmpty();
        scenario.Restored.Watermarks.ShouldBeEmpty();
        scenario.Audits.Records.Count.ShouldBe(exportAudits);
    }

    [Fact]
    public async Task Replay_refuses_an_export_older_than_the_history_the_database_already_holds()
    {
        // Arrange
        var scenario = new DocumentDispositionExportScenario(Now);
        scenario.Source.Add(DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddMinutes(1)));
        scenario.Source.Add(DocumentDispositionTestData.Watermark(BackupPoint.AddMinutes(30)));
        var older = (await scenario.Export(null, TestContext.Current.CancellationToken)).Value;
        scenario.Restored.Add(DocumentDispositionTestData.Watermark(BackupPoint.AddMinutes(45)));
        var command = new ReplayDocumentDispositionHistoryExportCommand(BackupPoint, older, DocumentAuditTestData.CreateContext());

        // Act
        var result = await scenario.Send(command, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(DocumentDispositionHistoryErrors.AuthoritativeHistoryOlderThanRestore().ConvertError<GetDocumentDispositionReplayDto>());
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        scenario.Target.Calls.ShouldBeEmpty();
        scenario.Restored.Entries.ShouldBeEmpty();
    }

    [Fact]
    public void A_file_maps_to_the_same_export_content_it_was_written_from()
    {
        // Arrange
        var entries = DocumentDispositionExportTestData.OneOfEachKind(LineageId, BackupPoint.AddMinutes(1));
        var watermark = DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1));
        var export = DocumentDispositionHistoryExport.From(DocumentDispositionTestData.Snapshot(BackupPoint, watermark, entries), Now, DocumentDispositionExportTestData.Key).Value;

        // Act
        var mapped = DocumentDispositionHistoryExportMapper.MapToExport(DocumentDispositionHistoryExportMapper.MapToDto(export));

        // Assert
        var read = mapped.ShouldNotBeNull();
        read.Entries.ShouldBe(export.Entries);
        var restated = read with
        {
            Entries = export.Entries
        };
        restated.ShouldBe(export);
        read.Open(DocumentDispositionExportTestData.KeyRing).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Handlers_reject_a_missing_command()
    {
        // Arrange
        var scenario = new DocumentDispositionExportScenario(Now);

        // Act
        Func<Task> export = async () => await scenario.Send((ExportDocumentDispositionHistoryCommand)null!, TestContext.Current.CancellationToken);
        Func<Task> replay = async () => await scenario.Send((ReplayDocumentDispositionHistoryExportCommand)null!, TestContext.Current.CancellationToken);

        // Assert
        await export.ShouldThrow<ArgumentNullException>();
        await replay.ShouldThrow<ArgumentNullException>();
    }

    [Fact]
    public async Task An_export_is_signed_with_the_current_key_and_names_it()
    {
        // Arrange
        var scenario = new DocumentDispositionExportScenario(Now);
        scenario.Source.Add(DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddMinutes(1)));
        scenario.Source.Add(DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1)));

        // Act
        var file = (await scenario.Export(null, TestContext.Current.CancellationToken)).Value;

        // Assert
        var export = DocumentDispositionHistoryExportMapper.MapToExport(file).ShouldNotBeNull();
        file.KeyId.ShouldBe(DocumentDispositionExportTestData.Key.KeyId);
        file.AuthenticationTag.ShouldBe(export.ComputeAuthenticationTag(DocumentDispositionExportTestData.Key));
    }

    [Fact]
    public async Task Export_and_replay_are_refused_when_no_signing_key_is_configured()
    {
        // Arrange
        var signed = new DocumentDispositionExportScenario(Now);
        signed.Source.Add(DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddMinutes(1)));
        signed.Source.Add(DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1)));
        var file = (await signed.Export(null, TestContext.Current.CancellationToken)).Value;
        var unconfigured = new DocumentDispositionExportScenario(Now, null);
        unconfigured.Source.Add(DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1)));
        var exportCommand = new ExportDocumentDispositionHistoryCommand(null, DocumentAuditTestData.CreateContext());
        var replayCommand = new ReplayDocumentDispositionHistoryExportCommand(BackupPoint, file, DocumentAuditTestData.CreateContext());

        // Act
        var export = await unconfigured.Send(exportCommand, TestContext.Current.CancellationToken);
        var replay = await unconfigured.Send(replayCommand, TestContext.Current.CancellationToken);

        // Assert
        export.ShouldBe(DocumentDispositionHistoryErrors.SigningKeyNotConfigured().ConvertError<DocumentDispositionHistoryExportDto>());
        replay.ShouldBe(DocumentDispositionHistoryErrors.SigningKeyNotConfigured().ConvertError<GetDocumentDispositionReplayDto>());
        exportCommand.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        replayCommand.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        unconfigured.Source.SnapshotReadCount.ShouldBe(0);
        unconfigured.Target.Calls.ShouldBeEmpty();
        unconfigured.Restored.Entries.ShouldBeEmpty();
        unconfigured.Audits.Records.ShouldBeEmpty();
    }

    [Fact]
    public async Task Replay_refuses_a_file_changed_without_the_key_even_when_its_hash_was_restated()
    {
        // Arrange
        var scenario = new DocumentDispositionExportScenario(Now);
        scenario.Source.Add(DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddMinutes(1)));
        scenario.Source.Add(DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1)));
        var file = (await scenario.Export(null, TestContext.Current.CancellationToken)).Value;
        var export = DocumentDispositionHistoryExportMapper.MapToExport(file).ShouldNotBeNull();
        var forged = DocumentDispositionExportTestData.Rehash(export with
        {
            Entries = [export.Entries[0] with { TargetId = Guid.CreateVersion7() }],
        });
        var command = new ReplayDocumentDispositionHistoryExportCommand(
            BackupPoint, DocumentDispositionHistoryExportMapper.MapToDto(forged), DocumentAuditTestData.CreateContext());

        // Act
        var result = await scenario.Send(command, TestContext.Current.CancellationToken);

        // Assert
        forged.ContentSha256.ShouldBe(forged.ComputeContentSha256());
        result.ShouldBe(DocumentDispositionHistoryErrors.ExportAuthenticationFailed().ConvertError<GetDocumentDispositionReplayDto>());
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
        scenario.Target.Calls.ShouldBeEmpty();
        scenario.Restored.Entries.ShouldBeEmpty();
        scenario.Restored.Watermarks.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_deployment_that_changed_its_key_replays_an_earlier_export_only_while_it_lists_the_earlier_key()
    {
        // Arrange
        var earlier = new DocumentDispositionExportScenario(Now);
        earlier.Source.Add(DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddMinutes(1)));
        earlier.Source.Add(DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1)));
        var file = (await earlier.Export(null, TestContext.Current.CancellationToken)).Value;
        var listing = new DocumentDispositionExportScenario(
            Now, DocumentDispositionHistoryKeyRing.Create(DocumentDispositionExportTestData.OtherKey, [DocumentDispositionExportTestData.Key]).Value);
        var dropped = new DocumentDispositionExportScenario(
            Now, DocumentDispositionHistoryKeyRing.Create(DocumentDispositionExportTestData.OtherKey, []).Value);

        // Act
        var replayed = await listing.Replay(BackupPoint, file, TestContext.Current.CancellationToken);
        var refused = await dropped.Replay(BackupPoint, file, TestContext.Current.CancellationToken);

        // Assert
        replayed.IsSuccess.ShouldBeTrue();
        listing.Restored.Entries.Count.ShouldBe(1);
        refused.ShouldBe(DocumentDispositionHistoryErrors.ExportSigningKeyUnknown().ConvertError<GetDocumentDispositionReplayDto>());
        dropped.Restored.Entries.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_export_of_too_many_entries_is_refused_by_their_count_without_reading_them()
    {
        // Arrange
        var scenario = new DocumentDispositionExportScenario(Now);
        for (var index = 0; index <= DocumentDispositionLimits.MaxExportEntries; index++)
        {
            scenario.Source.Add(DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddMinutes(1)));
        }

        scenario.Source.Add(DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddHours(2)));
        scenario.Source.Add(DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1)));
        var command = new ExportDocumentDispositionHistoryCommand(null, DocumentAuditTestData.CreateContext());

        // Act
        var tooLarge = await scenario.Send(command, TestContext.Current.CancellationToken);
        var readsAfterRefusal = scenario.Source.SnapshotReadCount;
        var narrowed = await scenario.Export(BackupPoint.AddMinutes(2), TestContext.Current.CancellationToken);

        // Assert
        tooLarge.ShouldBe(DocumentDispositionHistoryErrors.ExportTooLarge().ConvertError<DocumentDispositionHistoryExportDto>());
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        readsAfterRefusal.ShouldBe(0);
        narrowed.IsSuccess.ShouldBeTrue();
        narrowed.Value.EntryCount.ShouldBe(0);
    }
}
