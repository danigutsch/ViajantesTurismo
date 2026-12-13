using Npgsql;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

/// <summary>
/// Restores file-level copies of an Admin database taken at a backup point and shows that only a replay of the
/// authoritative disposition history, bounded by its completeness watermark, recovers the source's surviving records.
/// </summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, ViajantesTurismo.Admin.Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class DocumentDispositionReplayPostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task Matching_audit_purge_counts_leave_different_survivors_until_the_full_history_replay_restores_the_source()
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
        await using var holdsOnly = await source.CaptureBackup(fixture, ct);
        await using var replayed = await source.CaptureBackup(fixture, ct);
        sourceClock.CurrentInstant = purgedAt;
        await sourceHarness.Release(firstDocument, firstHold, ct);
        _ = await sourceHarness.Place(secondDocument, ct);
        var sourceCounts = await sourceHarness.PurgeAudits(ct);
        sourceClock.CurrentInstant = laterHoldAt;
        _ = await sourceHarness.Place(thirdDocument, ct);
        sourceClock.CurrentInstant = recoveryAt;
        var watermark = await sourceHarness.RecordWatermark(laterHoldAt, ct);
        var authoritative = await sourceHarness.ReadHistory(DocumentDispositionHistorySnapshot.StartFor(backupPoint), ct);
        await using var staleHarness = DocumentHoldPostgreSqlHarness.Create(stale.ConnectionString, timeProvider: new FakeTimeProvider(purgedAt));
        var recoveryClock = new FakeTimeProvider(recoveryAt);
        await using var holdsOnlyHarness = DocumentHoldPostgreSqlHarness.Create(holdsOnly.ConnectionString, timeProvider: recoveryClock);
        await using var replayHarness = DocumentHoldPostgreSqlHarness.Create(replayed.ConnectionString, timeProvider: recoveryClock);
        var holdEntriesOnly = authoritative with
        {
            Entries = [.. authoritative.Entries.Where(entry => entry.Kind != DocumentDispositionKind.AuditRecordPurged)],
        };
        var uncovered = DocumentDispositionWatermark.Advance(backupPoint.AddSeconds(-1), null, "system:history-export", recoveryAt).Value;
        var missingWatermark = authoritative with
        {
            Watermark = null,
        };
        var notCoveringWatermark = authoritative with
        {
            Watermark = uncovered,
        };
        Guid[] expectedSourceSurvivors = [.. new[] { secondAudit.Id, freshAudit.Id }.Order()];
        Guid[] expectedStaleSurvivors = [.. new[] { firstAudit.Id, freshAudit.Id }.Order()];
        Guid[] expectedHoldsOnlySurvivors = [.. new[] { secondAudit.Id, thirdAudit.Id, freshAudit.Id }.Order()];
        Guid[] expectedPurgedAudits = [.. new[] { firstAudit.Id, thirdAudit.Id }.Order()];

        // Act
        var staleCounts = await staleHarness.PurgeAudits(ct);
        var holdsOnlyReplay = await holdsOnlyHarness.Replay(backupPoint, holdEntriesOnly, ct);
        var holdsOnlyCounts = await holdsOnlyHarness.PurgeAudits(ct);
        var withoutWatermark = await replayHarness.Replay(backupPoint, missingWatermark, ct);
        var notCovering = await replayHarness.Replay(backupPoint, notCoveringWatermark, ct);
        var refusedHolds = await replayHarness.ReadHolds(ct);
        var refusedEntries = await replayed.GetDispositionEntries(ct);
        var replay = await replayHarness.Replay(backupPoint, authoritative, ct);
        var replayedCounts = await replayHarness.PurgeAudits(ct);
        var replayedSurvivors = await replayed.GetSeededAuditIds(ct);
        var replayedHolds = await replayHarness.ReadHolds(ct);
        var sourceHolds = await sourceHarness.ReadHolds(ct);
        var replayedEntries = await replayed.GetDispositionEntries(ct);
        var sourceEntries = await source.GetDispositionEntries(ct);
        var rerun = await replayHarness.Replay(backupPoint, authoritative, ct);
        var sourceSurvivors = await source.GetSeededAuditIds(ct);
        var staleSurvivors = await stale.GetSeededAuditIds(ct);
        var holdsOnlySurvivors = await holdsOnly.GetSeededAuditIds(ct);
        var sourceEvidence = await source.GetPurgeEvidence(ct);
        var staleEvidence = await stale.GetPurgeEvidence(ct);

        // Assert
        watermark.IsSuccess.ShouldBeTrue();
        authoritative.Entries.Select(entry => entry.Kind).ShouldBe(
        [
            DocumentDispositionKind.HoldPlaced,
            DocumentDispositionKind.HoldPlaced,
            DocumentDispositionKind.HoldReleaseProposed,
            DocumentDispositionKind.HoldReleased,
            DocumentDispositionKind.AuditRecordPurged,
            DocumentDispositionKind.AuditRecordPurged,
            DocumentDispositionKind.HoldPlaced,
        ]);
        authoritative.Entries.Where(entry => entry.Kind == DocumentDispositionKind.AuditRecordPurged)
            .Select(entry => entry.TargetId).Order().ToArray().ShouldBe(expectedPurgedAudits);

        // The stale restore and the source report the same successful purge at the same cutoff yet keep different audits.
        var expectedCounts = new DocumentPurgeCounts(2, 1);
        sourceCounts.ShouldBe(expectedCounts);
        staleCounts.ShouldBe(expectedCounts);
        foreach (var evidence in new[] { sourceEvidence, staleEvidence })
        {
            var run = evidence.ShouldHaveSingleItem();
            var summary = (run.PurgedCount, run.HeldCount, run.RetentionCutoffUtc, run.Outcome);
            summary.ShouldBe((2, 1, purgedAt.UtcDateTime, DocumentAuditOutcome.Succeeded));
        }

        sourceSurvivors.ShouldBe(expectedSourceSurvivors);
        staleSurvivors.ShouldBe(expectedStaleSurvivors);

        // Replaying the hold changes and release requests alone re-holds the third lineage and so reintroduces its purged audit.
        holdsOnlyReplay.Value.ShouldBe(new DocumentRestoreReplayReport(4, 0, 1, 0, laterHoldAt));
        holdsOnlyCounts.ShouldBe(new DocumentPurgeCounts(1, 2));
        holdsOnlySurvivors.ShouldBe(expectedHoldsOnlySurvivors);

        // A replay without a covering watermark is refused and leaves the restore untouched.
        withoutWatermark.ShouldBe(DocumentDispositionHistoryErrors.WatermarkMissing().ConvertError<DocumentRestoreReplayReport>());
        notCovering.ShouldBe(DocumentDispositionHistoryErrors.WatermarkDoesNotCoverBackupPoint().ConvertError<DocumentRestoreReplayReport>());
        refusedHolds.ShouldBe([(firstHold, false)]);
        refusedEntries.ShouldHaveSingleItem().Kind.ShouldBe(DocumentDispositionKind.HoldPlaced);

        // The full replay reproduces the source's surviving audits, holds and history, and a rerun changes nothing.
        replay.Value.ShouldBe(new DocumentRestoreReplayReport(6, 0, 1, 0, laterHoldAt));
        replayedCounts.ShouldBe(new DocumentPurgeCounts(0, 1));
        replayedSurvivors.ShouldBe(sourceSurvivors);
        replayedHolds.ShouldBe(sourceHolds);
        replayedEntries.Select(entry => entry.Id).ShouldBe(sourceEntries.Select(entry => entry.Id));
        rerun.Value.ShouldBe(new DocumentRestoreReplayReport(0, 0, 7, 0, laterHoldAt));
    }

    [Fact]
    public async Task Replay_removes_drafts_a_stale_hold_kept_and_their_emptied_lineages()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var backupPoint = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().AddMinutes(-5).ToUnixTimeSeconds());
        var purgedAt = backupPoint.AddMinutes(1);
        var recoveryAt = purgedAt + DocumentDispositionLimits.WatermarkSettlingPeriod + TimeSpan.FromMinutes(1);
        var created = backupPoint.AddDays(-DocumentLimits.DraftRetentionDays - 1);
        var unheld = DocumentInfrastructureTestData.CreateDocument(created);
        var released = DocumentInfrastructureTestData.CreateDocument(created);
        var unheldDraft = unheld.Revisions.ShouldHaveSingleItem().Id;
        var releasedDraft = released.Revisions.ShouldHaveSingleItem().Id;
        await using var source = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await source.Seed(unheld, released);
        var sourceClock = new FakeTimeProvider(backupPoint);
        await using var sourceHarness = DocumentHoldPostgreSqlHarness.Create(source.ConnectionString, timeProvider: sourceClock);
        var hold = await sourceHarness.Place(releasedDraft, ct);
        await using var stale = await source.CaptureBackup(fixture, ct);
        await using var replayed = await source.CaptureBackup(fixture, ct);
        sourceClock.CurrentInstant = purgedAt;
        await sourceHarness.Release(releasedDraft, hold, ct);
        var sourceCounts = await sourceHarness.PurgeDrafts(ct);
        sourceClock.CurrentInstant = recoveryAt;
        _ = await sourceHarness.RecordWatermark(purgedAt, ct);
        var authoritative = await sourceHarness.ReadHistory(DocumentDispositionHistorySnapshot.StartFor(backupPoint), ct);
        await using var staleHarness = DocumentHoldPostgreSqlHarness.Create(stale.ConnectionString, timeProvider: new FakeTimeProvider(purgedAt));
        await using var replayHarness = DocumentHoldPostgreSqlHarness.Create(replayed.ConnectionString, timeProvider: new FakeTimeProvider(recoveryAt));

        // Act
        var staleCounts = await staleHarness.PurgeDrafts(ct);
        var replay = await replayHarness.Replay(backupPoint, authoritative, ct);
        var replayedCounts = await replayHarness.PurgeDrafts(ct);
        var staleDocuments = await stale.GetRevisions(ct);
        var replayedDocuments = await replayed.GetRevisions(ct);
        var replayedLineages = await replayed.GetDocumentCount(ct);
        var sourceLineages = await source.GetDocumentCount(ct);
        var replayedHolds = await replayHarness.ReadHolds(ct);

        // Assert
        sourceCounts.ShouldBe(new DocumentPurgeCounts(2, 0));
        authoritative.Entries.Select(entry => entry.Kind).ShouldBe(
        [
            DocumentDispositionKind.HoldPlaced,
            DocumentDispositionKind.HoldReleaseProposed,
            DocumentDispositionKind.HoldReleased,
            DocumentDispositionKind.DraftRevisionPurged,
            DocumentDispositionKind.DraftRevisionPurged,
        ]);
        authoritative.Entries.Take(3).Select(entry => entry.TargetId).ShouldBe([hold, hold, hold]);
        (Guid TargetId, Guid? DocumentLineageId)[] expectedPurges =
            [.. new[] { (unheldDraft, (Guid?)unheld.Id), (releasedDraft, (Guid?)released.Id) }.OrderBy(pair => pair.Item1)];
        var purges = authoritative.Entries.Skip(3).Select(entry => (entry.TargetId, entry.DocumentLineageId)).OrderBy(pair => pair.TargetId).ToArray();
        purges.ShouldBe(expectedPurges);
        staleCounts.ShouldBe(new DocumentPurgeCounts(1, 1));
        staleDocuments.Select(revision => revision.Id).ShouldBe([releasedDraft]);
        replay.Value.ShouldBe(new DocumentRestoreReplayReport(4, 0, 1, 0, purgedAt));
        replayedCounts.ShouldBe(new DocumentPurgeCounts(0, 0));
        replayedDocuments.ShouldBeEmpty();
        replayedLineages.ShouldBe(sourceLineages);
        sourceLineages.ShouldBe(0);
        replayedHolds.ShouldBe([(hold, true)]);
    }

    [Fact]
    public async Task An_idempotency_entry_purged_after_the_backup_is_removed_again_by_the_replay()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var backupPoint = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().AddMinutes(-5).ToUnixTimeSeconds());
        var purgedAt = backupPoint.AddMinutes(1);
        var recoveryAt = purgedAt + DocumentDispositionLimits.WatermarkSettlingPeriod + TimeSpan.FromMinutes(1);
        var expired = backupPoint - DocumentCommandIdempotency.ReplayWindow - TimeSpan.FromDays(1);
        var lineage = Guid.CreateVersion7();
        const string scope = "admin.documents.generate-contract-draft:booking";
        await using var source = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await source.SeedIdempotencyEntry(scope, "expired-1", expired, expired.AddMinutes(1), lineage.ToString("N"), ct);
        await source.SeedIdempotencyEntry(scope, "fresh-1", backupPoint.AddDays(-1), backupPoint.AddDays(-1), lineage.ToString("N"), ct);
        await using var replayed = await source.CaptureBackup(fixture, ct);
        var sourceClock = new FakeTimeProvider(purgedAt);
        await using var sourceHarness = DocumentHoldPostgreSqlHarness.Create(source.ConnectionString, timeProvider: sourceClock);
        var sourceCounts = await sourceHarness.PurgeIdempotencyEntries(ct);
        sourceClock.CurrentInstant = recoveryAt;
        var watermark = await sourceHarness.RecordWatermark(purgedAt, ct);
        var authoritative = await sourceHarness.ReadHistory(DocumentDispositionHistorySnapshot.StartFor(backupPoint), ct);
        await using var replayHarness = DocumentHoldPostgreSqlHarness.Create(replayed.ConnectionString, timeProvider: new FakeTimeProvider(recoveryAt));

        // Act
        var restoredKeys = await replayed.GetIdempotencyKeys(ct);
        var replay = await replayHarness.Replay(backupPoint, authoritative, ct);
        var replayedKeys = await replayed.GetIdempotencyKeys(ct);
        var rerun = await replayHarness.Replay(backupPoint, authoritative, ct);
        var sourceKeys = await source.GetIdempotencyKeys(ct);

        // Assert
        sourceCounts.ShouldBe(new DocumentPurgeCounts(1, 0));
        watermark.IsSuccess.ShouldBeTrue();
        sourceKeys.ShouldBe(["fresh-1"]);
        var purge = authoritative.Entries.ShouldHaveSingleItem();
        (purge.Kind, purge.IdempotencyScope, purge.IdempotencyKey, purge.DocumentLineageId, purge.OccurredAt)
            .ShouldBe((DocumentDispositionKind.IdempotencyEntryPurged, scope, "expired-1", (Guid?)lineage, purgedAt));

        // The restore taken before the purge brings the purged entry back, and only the replay removes it again.
        restoredKeys.ShouldBe(["expired-1", "fresh-1"]);
        replay.Value.ShouldBe(new DocumentRestoreReplayReport(1, 0, 0, 0, purgedAt));
        replayedKeys.ShouldBe(sourceKeys);
        rerun.Value.ShouldBe(new DocumentRestoreReplayReport(0, 0, 1, 0, purgedAt));
    }

    [Fact]
    public async Task A_rolled_back_idempotency_purge_records_nothing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var now = TimeProvider.System.GetUtcNow();
        var expired = now - DocumentCommandIdempotency.ReplayWindow - TimeSpan.FromDays(1);
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await scenario.SeedIdempotencyEntry(
            "admin.documents.generate-contract-draft:booking", "expired-1", expired, expired.AddMinutes(1), Guid.CreateVersion7().ToString("N"), ct);
        await using var harness = DocumentHoldPostgreSqlHarness.Create(
            scenario.ConnectionString, timeProvider: new FakeTimeProvider(now));

        // Act
        var (counts, entriesBeforeRollback) = await harness.PurgeIdempotencyAndRollBack(now - DocumentCommandIdempotency.ReplayWindow, ct);
        var entries = await scenario.GetDispositionEntries(ct);
        var keys = await scenario.GetIdempotencyKeys(ct);

        // Assert
        counts.Purged.ShouldBe(1);
        entriesBeforeRollback.ShouldBe(1);
        entries.ShouldBeEmpty();
        keys.ShouldBe(["expired-1"]);
    }

    [Fact]
    public async Task The_history_tables_reject_update_delete_and_truncate()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await scenario.Seed();
        var now = TimeProvider.System.GetUtcNow();
        await using var harness = DocumentHoldPostgreSqlHarness.Create(scenario.ConnectionString, timeProvider: new FakeTimeProvider(now));
        var watermark = await harness.RecordWatermark(now - DocumentDispositionLimits.WatermarkSettlingPeriod, ct);
        await scenario.InsertDispositionEntry(ct);

        // Act
        var states = await scenario.AttemptDispositionHistoryMutations(ct);
        var rows = await scenario.CountDispositionHistoryRows(ct);

        // Assert
        watermark.IsSuccess.ShouldBeTrue();
        states.ShouldBe(Enumerable.Repeat(PostgresErrorCodes.CheckViolation, 6));
        rows.ShouldBe(2L);
    }
}
