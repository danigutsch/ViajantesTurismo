using System.Text;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

/// <summary>
/// Takes the disposition history out of a source database as an export file, restores a file-level copy taken at a backup
/// point, and shows that replaying the file keeps the records purged after the backup removed and refuses a changed, forged or
/// older file.
/// </summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, ViajantesTurismo.Admin.Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class DocumentDispositionExportReplayPostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task An_export_file_replayed_into_a_restore_keeps_purged_audits_removed_and_a_changed_or_older_file_is_refused()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var backupPoint = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().AddMinutes(-5).ToUnixTimeSeconds());
        var purgedAt = backupPoint.AddMinutes(1);
        var laterHoldAt = purgedAt.AddMinutes(1);
        var recoveryAt = laterHoldAt + DocumentDispositionLimits.WatermarkSettlingPeriod + TimeSpan.FromMinutes(1);
        var expired = backupPoint.UtcDateTime.AddMonths(-DocumentAuditLimits.RetentionMonths - 1);
        var first = DocumentInfrastructureTestData.CreateDocument(backupPoint.AddMonths(-DocumentAuditLimits.RetentionMonths - 1).AddDays(-1));
        var second = DocumentInfrastructureTestData.CreateDocument(backupPoint.AddMonths(-DocumentAuditLimits.RetentionMonths - 1).AddDays(-1));
        var third = DocumentInfrastructureTestData.CreateDocument(backupPoint.AddMonths(-DocumentAuditLimits.RetentionMonths - 1).AddDays(-1));
        var firstDocument = first.Revisions.ShouldHaveSingleItem().Id;
        var secondDocument = second.Revisions.ShouldHaveSingleItem().Id;
        var thirdDocument = third.Revisions.ShouldHaveSingleItem().Id;
        var firstAudit = DocumentAuditInfrastructureTestData.CreateRecord(expired, firstDocument, first.BookingId);
        var secondAudit = DocumentAuditInfrastructureTestData.CreateRecord(expired, secondDocument, second.BookingId);
        var thirdAudit = DocumentAuditInfrastructureTestData.CreateRecord(expired, thirdDocument, third.BookingId);
        var freshAudit = DocumentAuditInfrastructureTestData.CreateRecord(backupPoint.UtcDateTime.AddDays(-1), secondDocument, second.BookingId);
        await using var source = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await source.Seed(first, second, third);
        var sourceClock = new FakeTimeProvider(backupPoint);
        await using var sourceHarness = DocumentHoldPostgreSqlHarness.Create(source.ConnectionString, timeProvider: sourceClock);
        foreach (var audit in new[] { firstAudit, secondAudit, thirdAudit, freshAudit })
        {
            await sourceHarness.SaveAudit(audit, ct);
        }

        var firstHold = await sourceHarness.Place(firstDocument, ct);
        await using var stale = await source.CaptureBackup(fixture, ct);
        await using var restored = await source.CaptureBackup(fixture, ct);
        sourceClock.CurrentInstant = purgedAt;
        await sourceHarness.Release(firstDocument, firstHold, ct);
        _ = await sourceHarness.Place(secondDocument, ct);
        var sourceCounts = await sourceHarness.PurgeAudits(ct);
        sourceClock.CurrentInstant = laterHoldAt;
        _ = await sourceHarness.Place(thirdDocument, ct);
        sourceClock.CurrentInstant = recoveryAt;
        var beforeWatermark = await sourceHarness.ExportFile(null, Guid.CreateVersion7().ToString("N"), ct);
        var watermark = await sourceHarness.RecordWatermark(laterHoldAt, ct);
        var exportCorrelation = Guid.CreateVersion7().ToString("N");
        var exported = await sourceHarness.ExportFile(DocumentDispositionHistorySnapshot.StartFor(backupPoint), exportCorrelation, ct);
        var file = exported.Value;
        var purgedAuditId = firstAudit.Id.ToString();
        var changedFile = Encoding.UTF8.GetBytes(
            Encoding.UTF8.GetString(file).Replace(purgedAuditId, Guid.CreateVersion7().ToString(), StringComparison.Ordinal));
        var forgedFile = DocumentHoldPostgreSqlHarness.ForgeFile(file, firstAudit.Id, secondAudit.Id);
        await using var staleHarness = DocumentHoldPostgreSqlHarness.Create(stale.ConnectionString, timeProvider: new FakeTimeProvider(purgedAt));
        var restoreClock = new FakeTimeProvider(recoveryAt);
        await using var restoreHarness = DocumentHoldPostgreSqlHarness.Create(restored.ConnectionString, timeProvider: restoreClock);
        var changedCorrelation = Guid.CreateVersion7().ToString("N");
        var forgedCorrelation = Guid.CreateVersion7().ToString("N");
        var replayCorrelation = Guid.CreateVersion7().ToString("N");
        var olderCorrelation = Guid.CreateVersion7().ToString("N");
        Guid[] expectedSourceSurvivors = [.. new[] { secondAudit.Id, freshAudit.Id }.Order()];
        Guid[] expectedStaleSurvivors = [.. new[] { firstAudit.Id, freshAudit.Id }.Order()];

        // Act
        var staleCounts = await staleHarness.PurgeAudits(ct);
        var changed = await restoreHarness.ReplayFile(backupPoint, changedFile, changedCorrelation, ct);
        var forged = await restoreHarness.ReplayFile(backupPoint, forgedFile, forgedCorrelation, ct);
        var entriesAfterRefusal = await restored.GetDispositionEntries(ct);
        var holdsAfterRefusal = await restoreHarness.ReadHolds(ct);
        var replay = await restoreHarness.ReplayFile(backupPoint, file, replayCorrelation, ct);
        var restoredCounts = await restoreHarness.PurgeAudits(ct);
        var restoredSurvivors = await restored.GetSeededAuditIds(ct);
        var restoredHolds = await restoreHarness.ReadHolds(ct);
        var restoredEntries = await restored.GetDispositionEntries(ct);
        var rerun = await restoreHarness.ReplayFile(backupPoint, file, Guid.CreateVersion7().ToString("N"), ct);
        restoreClock.CurrentInstant = recoveryAt.AddHours(1);
        var laterWatermark = await restoreHarness.RecordWatermark(laterHoldAt.AddMinutes(30), ct);
        var older = await restoreHarness.ReplayFile(backupPoint, file, olderCorrelation, ct);
        var sourceSurvivors = await source.GetSeededAuditIds(ct);
        var staleSurvivors = await stale.GetSeededAuditIds(ct);
        var sourceHolds = await sourceHarness.ReadHolds(ct);
        var sourceEntries = await source.GetDispositionEntries(ct);
        var exportAudit = await source.GetDocumentAuditsForCorrelation(exportCorrelation, ct);
        var changedAudit = await restored.GetDocumentAuditsForCorrelation(changedCorrelation, ct);
        var forgedAudit = await restored.GetDocumentAuditsForCorrelation(forgedCorrelation, ct);
        var replayAudit = await restored.GetDocumentAuditsForCorrelation(replayCorrelation, ct);
        var olderAudit = await restored.GetDocumentAuditsForCorrelation(olderCorrelation, ct);

        // Assert
        // An export needs a watermark; with one, the file holds the history from the settling period before the backup point.
        beforeWatermark.ShouldBe(DocumentDispositionHistoryErrors.WatermarkMissing().ConvertError<byte[]>());
        watermark.IsSuccess.ShouldBeTrue();
        exported.IsSuccess.ShouldBeTrue();
        sourceCounts.ShouldBe(new DocumentPurgeCounts(2, 1));
        var exportRecord = exportAudit.ShouldHaveSingleItem();
        (exportRecord.Operation, exportRecord.Outcome, exportRecord.ReasonCode, exportRecord.DocumentId)
            .ShouldBe((DocumentAuditOperation.ExportDispositionHistory, DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.None, null));

        // Without the file, the restore purges by its stale holds and keeps an audit the source removed.
        staleCounts.ShouldBe(new DocumentPurgeCounts(2, 1));
        sourceSurvivors.ShouldBe(expectedSourceSurvivors);
        staleSurvivors.ShouldBe(expectedStaleSurvivors);

        // A changed file fails its hash, leaves the restore untouched and is audited as a rejection.
        changed.ShouldBe(DocumentDispositionHistoryErrors.ExportIntegrityFailed().ConvertError<GetDocumentDispositionReplayDto>());
        entriesAfterRefusal.ShouldHaveSingleItem().Kind.ShouldBe(DocumentDispositionKind.HoldPlaced);
        holdsAfterRefusal.ShouldBe([(firstHold, false)]);
        var changedRecord = changedAudit.ShouldHaveSingleItem();
        (changedRecord.Operation, changedRecord.Outcome, changedRecord.ReasonCode)
            .ShouldBe((DocumentAuditOperation.ReplayDispositionHistory, DocumentAuditOutcome.Rejected, DocumentAuditReasonCode.ValidationRejected));

        // A file that names the surviving audit as purged, with its hash restated, is refused by its tag: the forger has no key.
        forged.ShouldBe(DocumentDispositionHistoryErrors.ExportAuthenticationFailed().ConvertError<GetDocumentDispositionReplayDto>());
        var forgedRecord = forgedAudit.ShouldHaveSingleItem();
        (forgedRecord.Operation, forgedRecord.Outcome, forgedRecord.ReasonCode)
            .ShouldBe((DocumentAuditOperation.ReplayDispositionHistory, DocumentAuditOutcome.Rejected, DocumentAuditReasonCode.ValidationRejected));

        // The replay reproduces the source's surviving audits, holds and history, and reports what it applied by kind.
        replay.IsSuccess.ShouldBeTrue();
        var summary = replay.Value;
        (summary.CompleteThrough, summary.Applied, summary.AlreadyApplied, summary.AlreadyPresent, summary.RegenerationRequired)
            .ShouldBe((laterHoldAt, 6, 0, 1, 0));
        summary.Kinds.Select(kind => (kind.Kind, kind.Applied)).ShouldBe(
        [
            (nameof(DocumentDispositionKind.AuditRecordPurged), 2),
            (nameof(DocumentDispositionKind.HoldPlaced), 2),
            (nameof(DocumentDispositionKind.HoldReleaseProposed), 1),
            (nameof(DocumentDispositionKind.HoldReleased), 1),
        ]);
        summary.RegenerationLineageIds.ShouldBeEmpty();
        restoredCounts.ShouldBe(new DocumentPurgeCounts(0, 1));
        restoredSurvivors.ShouldBe(sourceSurvivors);
        restoredHolds.ShouldBe(sourceHolds);
        restoredEntries.Select(entry => entry.Id).ShouldBe(sourceEntries.Select(entry => entry.Id));
        var replayRecord = replayAudit.ShouldHaveSingleItem();
        (replayRecord.Operation, replayRecord.Outcome, replayRecord.ReasonCode)
            .ShouldBe((DocumentAuditOperation.ReplayDispositionHistory, DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualOperation));

        // A repeated replay changes nothing, and once the restore records a later watermark the same file is too old.
        var repeated = rerun.Value;
        (repeated.Applied, repeated.AlreadyApplied, repeated.AlreadyPresent).ShouldBe((0, 0, 7));
        repeated.Kinds.ShouldBeEmpty();
        laterWatermark.IsSuccess.ShouldBeTrue();
        older.ShouldBe(DocumentDispositionHistoryErrors.AuthoritativeHistoryOlderThanRestore().ConvertError<GetDocumentDispositionReplayDto>());
        var olderRecord = olderAudit.ShouldHaveSingleItem();
        (olderRecord.Operation, olderRecord.Outcome, olderRecord.ReasonCode)
            .ShouldBe((DocumentAuditOperation.ReplayDispositionHistory, DocumentAuditOutcome.Rejected, DocumentAuditReasonCode.StateConflict));
    }
}
