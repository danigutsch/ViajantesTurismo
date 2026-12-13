using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentDispositionHistoryExportTests
{
    private static readonly DateTimeOffset BackupPoint = new(2026, 11, 29, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset ExportedAt = BackupPoint.AddHours(3);
    private static readonly Guid LineageId = Guid.CreateVersion7();

    [Fact]
    public void An_export_describes_itself_and_keeps_only_the_entries_its_watermark_covers()
    {
        // Arrange
        var watermark = DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1));
        var covered = DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddMinutes(5));
        var earlier = DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddMinutes(1));
        var beyond = DocumentDispositionTestData.Removal(LineageId, BackupPoint.AddHours(2));
        var snapshot = DocumentDispositionTestData.Snapshot(BackupPoint, watermark, covered, beyond, earlier);

        // Act
        var result = DocumentDispositionHistoryExport.From(snapshot, ExportedAt, DocumentDispositionExportTestData.Key);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var export = result.Value;
        (export.Format, export.FormatVersion, export.ExportedAt, export.Since)
            .ShouldBe((DocumentDispositionHistoryExport.FormatName, DocumentDispositionHistoryExport.CurrentFormatVersion, ExportedAt, snapshot.Since));
        export.Watermark.ShouldBe(watermark.ToExport());
        export.EntryCount.ShouldBe(2);
        export.Entries.Select(entry => entry.Id).ShouldBe([earlier.Id, covered.Id]);
        export.ContentSha256.Length.ShouldBe(DocumentDispositionLimits.ContentSha256Length);
    }

    [Fact]
    public void An_export_is_refused_without_a_watermark_or_above_the_entry_limit()
    {
        // Arrange
        var watermark = DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1));
        var unwatermarked = new DocumentDispositionHistorySnapshot(BackupPoint, [], null);
        var oversized = DocumentDispositionTestData.Snapshot(
            BackupPoint,
            watermark,
            [.. Enumerable.Range(0, DocumentDispositionLimits.MaxExportEntries + 1).Select(_ => DocumentDispositionTestData.Removal(LineageId, BackupPoint))]);

        // Act
        var withoutWatermark = DocumentDispositionHistoryExport.From(unwatermarked, ExportedAt, DocumentDispositionExportTestData.Key);
        var tooLarge = DocumentDispositionHistoryExport.From(oversized, ExportedAt, DocumentDispositionExportTestData.Key);

        // Assert
        withoutWatermark.ShouldBe(DocumentDispositionHistoryErrors.WatermarkMissing().ConvertError<DocumentDispositionHistoryExport>());
        tooLarge.ShouldBe(DocumentDispositionHistoryErrors.ExportTooLarge().ConvertError<DocumentDispositionHistoryExport>());
    }

    [Fact]
    public void Opening_an_export_returns_every_kind_of_entry_and_the_watermark_with_their_recorded_identifiers()
    {
        // Arrange
        var entries = DocumentDispositionExportTestData.OneOfEachKind(LineageId, BackupPoint.AddMinutes(1));
        var watermark = DocumentDispositionTestData.Watermark(BackupPoint.AddHours(1));
        var export = DocumentDispositionHistoryExport.From(DocumentDispositionTestData.Snapshot(BackupPoint, watermark, entries), ExportedAt, DocumentDispositionExportTestData.Key).Value;

        // Act
        var opened = export.Open(DocumentDispositionExportTestData.KeyRing);

        // Assert
        opened.IsSuccess.ShouldBeTrue();
        var snapshot = opened.Value;
        entries.Select(entry => entry.Kind).Distinct().Count().ShouldBe(Enum.GetValues<DocumentDispositionKind>().Length);
        snapshot.Since.ShouldBe(export.Since);
        snapshot.Watermark.ShouldNotBeNull().ToExport().ShouldBe(watermark.ToExport());
        snapshot.Entries.Select(entry => entry.ToExport()).ShouldBe(entries.Order(DocumentDispositionEntry.ReplayOrder).Select(entry => entry.ToExport()));
    }

    [Fact]
    public void Opening_refuses_an_unknown_format_or_version()
    {
        // Arrange
        var export = DocumentDispositionExportTestData.Export(BackupPoint, ExportedAt, LineageId);
        var expected = DocumentDispositionHistoryErrors.ExportFormatUnsupported().ConvertError<DocumentDispositionHistorySnapshot>();

        // Act
        var otherFormat = (export with
        {
            Format = "another.format"
        }).Open(DocumentDispositionExportTestData.KeyRing);
        var newerVersion = (export with
        {
            FormatVersion = DocumentDispositionHistoryExport.CurrentFormatVersion + 1
        }).Open(DocumentDispositionExportTestData.KeyRing);

        // Assert
        otherFormat.ShouldBe(expected);
        newerVersion.ShouldBe(expected);
    }

    [Fact]
    public void Opening_refuses_content_that_no_longer_matches_its_hash_or_its_entry_count()
    {
        // Arrange
        var export = DocumentDispositionExportTestData.Export(BackupPoint, ExportedAt, LineageId);
        var first = export.Entries[0];
        var expected = DocumentDispositionHistoryErrors.ExportIntegrityFailed().ConvertError<DocumentDispositionHistorySnapshot>();

        // Act
        var changedEntry = (export with
        {
            Entries = [first with { TargetId = Guid.CreateVersion7() }, .. export.Entries.Skip(1)]
        }).Open(DocumentDispositionExportTestData.KeyRing);
        var droppedEntry = (export with
        {
            Entries = [.. export.Entries.Skip(1)]
        }).Open(DocumentDispositionExportTestData.KeyRing);
        var droppedAndRecounted = (export with
        {
            Entries = [.. export.Entries.Skip(1)],
            EntryCount = export.EntryCount - 1
        }).Open(DocumentDispositionExportTestData.KeyRing);
        var movedWatermark = (export with
        {
            Watermark = export.Watermark with
            {
                CompleteThrough = export.Watermark.CompleteThrough.AddMinutes(-1)
            }
        }).Open(DocumentDispositionExportTestData.KeyRing);
        var movedStart = (export with
        {
            Since = export.Since.AddMinutes(-1)
        }).Open(DocumentDispositionExportTestData.KeyRing);
        var otherHash = (export with
        {
            ContentSha256 = new string('0', DocumentDispositionLimits.ContentSha256Length)
        }).Open(DocumentDispositionExportTestData.KeyRing);

        // Assert
        changedEntry.ShouldBe(expected);
        droppedEntry.ShouldBe(expected);
        droppedAndRecounted.ShouldBe(expected);
        movedWatermark.ShouldBe(expected);
        movedStart.ShouldBe(expected);
        otherHash.ShouldBe(expected);
    }

    [Fact]
    public void Opening_refuses_entries_the_application_could_not_have_recorded_even_when_a_holder_of_the_key_signed_them()
    {
        // Arrange
        var export = DocumentDispositionExportTestData.Export(BackupPoint, ExportedAt, LineageId);
        var first = export.Entries[0];
        var invalidEntry = DocumentDispositionHistoryErrors.InvalidEntry().ConvertError<DocumentDispositionHistorySnapshot>();
        var inconsistent = DocumentDispositionHistoryErrors.ExportInconsistent().ConvertError<DocumentDispositionHistorySnapshot>();

        // Act
        var unknownKind = DocumentDispositionExportTestData.Resign(export with
        {
            Entries = [first with { Kind = "Unknown" }]
        }).Open(DocumentDispositionExportTestData.KeyRing);
        var numericKind = DocumentDispositionExportTestData.Resign(export with
        {
            Entries = [first with { Kind = "4" }]
        }).Open(DocumentDispositionExportTestData.KeyRing);
        var extraField = DocumentDispositionExportTestData.Resign(export with
        {
            Entries = [first with { ContentSha256 = new string('a', 64) }]
        }).Open(DocumentDispositionExportTestData.KeyRing);
        var emptyId = DocumentDispositionExportTestData.Resign(export with
        {
            Entries = [first with { Id = Guid.Empty }]
        }).Open(DocumentDispositionExportTestData.KeyRing);
        var localTime = DocumentDispositionExportTestData.Resign(export with
        {
            Entries = [first with { OccurredAt = first.OccurredAt.ToOffset(TimeSpan.FromHours(2)) }]
        }).Open(DocumentDispositionExportTestData.KeyRing);
        var duplicate = DocumentDispositionExportTestData.Resign(export with
        {
            Entries = [first, first]
        }).Open(DocumentDispositionExportTestData.KeyRing);
        var beyondWatermark = DocumentDispositionExportTestData.Resign(
            export with
            {
                Entries = [first with { OccurredAt = export.Watermark.CompleteThrough.AddTicks(1) }]
            }).Open(DocumentDispositionExportTestData.KeyRing);
        var beforeStart = DocumentDispositionExportTestData.Resign(export with
        {
            Entries = [first with { OccurredAt = export.Since.AddTicks(-1) }]
        }).Open(DocumentDispositionExportTestData.KeyRing);
        var unsettledWatermark = DocumentDispositionExportTestData.Resign(
            export with
            {
                Watermark = export.Watermark with
                {
                    RecordedAt = export.Watermark.CompleteThrough
                }
            }).Open(DocumentDispositionExportTestData.KeyRing);
        var watermarkFromTheFuture = DocumentDispositionExportTestData.Resign(export with
        {
            ExportedAt = export.Watermark.RecordedAt.AddTicks(-1)
        }).Open(DocumentDispositionExportTestData.KeyRing);

        // Assert
        unknownKind.ShouldBe(invalidEntry);
        numericKind.ShouldBe(invalidEntry);
        extraField.ShouldBe(invalidEntry);
        emptyId.ShouldBe(invalidEntry);
        localTime.ShouldBe(invalidEntry);
        duplicate.ShouldBe(inconsistent);
        beyondWatermark.ShouldBe(inconsistent);
        beforeStart.ShouldBe(inconsistent);
        unsettledWatermark.Status.ShouldBe(ResultStatus.Invalid);
        watermarkFromTheFuture.ShouldBe(inconsistent);
    }

    [Fact]
    public void An_exported_entry_holds_identifiers_codes_and_times_only()
    {
        // Arrange
        var change = new SubjectRequestRecordedChange(
            Guid.CreateVersion7(), Guid.CreateVersion7(), SubjectRequestKind.Erasure, SubjectRequestAction.Opened, "actor-0001", BackupPoint);
        var entry = DocumentDispositionEntry.SubjectRequestChanged(change).Value;

        // Act
        var exported = entry.ToExport();

        // Assert
        exported.ShouldBe(new DocumentDispositionEntryExport(entry.Id, nameof(DocumentDispositionKind.SubjectRequestOpened), change.CaseId, null, BackupPoint)
        {
            ActorId = "actor-0001",
            SubjectCustomerId = change.SubjectCustomerId,
            SubjectRequestKind = nameof(SubjectRequestKind.Erasure),
        });
    }

    [Fact]
    public void A_replay_refuses_history_that_ends_before_the_watermark_the_restore_already_holds()
    {
        // Arrange
        var older = DocumentDispositionTestData.Watermark(BackupPoint.AddMinutes(30));
        var held = DocumentDispositionTestData.Watermark(BackupPoint.AddMinutes(45));
        var restored = new DocumentRestoredHistory(new HashSet<Guid>(), null, 0, held);

        // Act
        var result = DocumentRestoreReplayPlan.Create(BackupPoint, DocumentDispositionTestData.Snapshot(BackupPoint, older), restored);

        // Assert
        result.ShouldBe(DocumentDispositionHistoryErrors.AuthoritativeHistoryOlderThanRestore().ConvertError<DocumentRestoreReplayPlan>());
    }
}
