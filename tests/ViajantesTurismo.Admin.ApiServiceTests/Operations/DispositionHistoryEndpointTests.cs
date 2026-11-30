using System.Text;
using SharedKernel.MalwareScanning;
using SharedKernel.Testing;
using SharedKernel.Testing.MalwareScanning;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.ApiServiceTests.Operations;

[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
public sealed class DispositionHistoryEndpointTests
{
    [Fact]
    public async Task The_sole_admin_records_a_watermark_exports_the_history_and_replays_the_file_into_a_restore()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var source = DispositionHistoryApiScenario.Create();
        await using var restore = DispositionHistoryApiScenario.Create();
        var occurredAt = source.SeedHistory();
        var completeThrough = occurredAt.AddHours(1);
        var backupPoint = occurredAt.AddMinutes(-30);

        // Act
        using var recorded = await source.RecordWatermark(completeThrough, ct);
        var watermark = await recorded.Content.ReadFromJsonAsync<GetDocumentDispositionWatermarkDto>(ct);
        using var exported = await source.Export(null, ct);
        var file = await exported.Content.ReadAsByteArrayAsync(ct);
        var export = await exported.Content.ReadFromJsonAsync<DocumentDispositionHistoryExportDto>(ct);
        using var replayed = await restore.Replay(backupPoint, file, ct);
        var summary = await replayed.Content.ReadFromJsonAsync<GetDocumentDispositionReplayDto>(ct);
        using var repeated = await restore.Replay(backupPoint, file, ct);
        var repeatedSummary = await repeated.Content.ReadFromJsonAsync<GetDocumentDispositionReplayDto>(ct);

        // Assert
        recorded.StatusCode.ShouldBe(HttpStatusCode.OK);
        var recordedWatermark = watermark.ShouldNotBeNull();
        (recordedWatermark.CompleteThrough, recordedWatermark.RecordedBy).ShouldBe((completeThrough, DispositionHistoryApiScenario.Subject));

        exported.StatusCode.ShouldBe(HttpStatusCode.OK);
        exported.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/json");
        var disposition = exported.Content.Headers.ContentDisposition.ShouldNotBeNull();
        disposition.DispositionType.ShouldBe("attachment");
        disposition.FileName.ShouldNotBeNull().ShouldStartWith("document-disposition-history-", StringComparison.Ordinal);
        exported.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        exported.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        var exportedFile = export.ShouldNotBeNull();
        (exportedFile.Format, exportedFile.FormatVersion, exportedFile.EntryCount, exportedFile.Since)
            .ShouldBe((DocumentDispositionHistoryExport.FormatName, 2, 2, DateTimeOffset.UnixEpoch));
        exportedFile.KeyId.ShouldBe("test-2026-11");
        exportedFile.AuthenticationTag.ShouldNotBeNull().Length.ShouldBe(DocumentDispositionHistoryExport.AuthenticationTagLength);
        exportedFile.Watermark.Id.ShouldBe(recordedWatermark.Id);

        replayed.StatusCode.ShouldBe(HttpStatusCode.OK);
        var applied = summary.ShouldNotBeNull();
        (applied.CompleteThrough, applied.Applied, applied.AlreadyApplied, applied.AlreadyPresent, applied.RegenerationRequired)
            .ShouldBe((completeThrough, 2, 0, 0, 0));
        applied.Kinds.Select(kind => (kind.Kind, kind.Applied)).ShouldBe([("AuditRecordPurged", 1), ("HoldPlaced", 1)]);
        applied.RegenerationLineageIds.ShouldBeEmpty();
        restore.Target.Calls.ShouldBe(2);
        restore.History.Entries.Select(entry => entry.Id).Order().ShouldBe(source.History.Entries.Select(entry => entry.Id).Order());
        restore.History.Watermarks.ShouldHaveSingleItem().Id.ShouldBe(recordedWatermark.Id);

        repeated.StatusCode.ShouldBe(HttpStatusCode.OK);
        var unchanged = repeatedSummary.ShouldNotBeNull();
        (unchanged.Applied, unchanged.AlreadyPresent).ShouldBe((0, 2));
        restore.Target.Calls.ShouldBe(2);
        restore.History.Entries.Count.ShouldBe(2);

        source.Audits.Records.Select(record => (record.Operation, record.Outcome, record.ActorId, record.DocumentId)).ShouldBe(
            [(DocumentAuditOperation.ExportDispositionHistory, DocumentAuditOutcome.Succeeded, DispositionHistoryApiScenario.Subject, null)]);
        restore.Audits.Records.Select(record => (record.Operation, record.Outcome, record.ReasonCode)).ShouldBe(
        [
            (DocumentAuditOperation.ReplayDispositionHistory, DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualOperation),
            (DocumentAuditOperation.ReplayDispositionHistory, DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualOperation),
        ]);
    }

    [Fact]
    public async Task A_watermark_must_be_settled_and_cannot_move_backwards()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = DispositionHistoryApiScenario.Create();
        var now = TimeProvider.System.GetUtcNow();
        var settled = DateTimeOffset.FromUnixTimeSeconds(now.AddHours(-1).ToUnixTimeSeconds());

        // Act
        using var unsettled = await scenario.RecordWatermark(now, ct);
        using var first = await scenario.RecordWatermark(settled, ct);
        using var regressed = await scenario.RecordWatermark(settled.AddMinutes(-1), ct);

        // Assert
        unsettled.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        regressed.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        scenario.History.Watermarks.ShouldHaveSingleItem().CompleteThrough.ShouldBe(settled);
    }

    [Fact]
    public async Task An_export_without_a_watermark_is_a_conflict_and_an_invalid_start_is_a_validation_problem()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = DispositionHistoryApiScenario.Create();
        _ = scenario.SeedHistory();

        // Act
        using var withoutWatermark = await scenario.Export(null, ct);
        using var notAnInstant = await scenario.Export("marker-0001", ct);
        var body = await notAnInstant.Content.ReadAsStringAsync(ct);
        using var localInstant = await scenario.Export("2026-11-29T09:00:00.0000000-03:00", ct);

        // Assert
        withoutWatermark.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        notAnInstant.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        localInstant.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        body.ShouldNotContain("marker-0001", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_replay_refuses_a_changed_file_an_unknown_version_and_a_missing_backup_point_without_touching_the_restore()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var source = DispositionHistoryApiScenario.Create();
        await using var restore = DispositionHistoryApiScenario.Create();
        var occurredAt = source.SeedHistory();
        var backupPoint = occurredAt.AddMinutes(-30);
        using var recorded = await source.RecordWatermark(occurredAt.AddHours(1), ct);
        using var exported = await source.Export(null, ct);
        var text = await exported.Content.ReadAsStringAsync(ct);
        var targetId = source.History.Entries[0].TargetId.ToString();
        var changed = Encoding.UTF8.GetBytes(text.Replace(targetId, Guid.CreateVersion7().ToString(), StringComparison.Ordinal));
        var newer = Encoding.UTF8.GetBytes(text.Replace("\"formatVersion\":2", "\"formatVersion\":3", StringComparison.Ordinal));
        var valid = Encoding.UTF8.GetBytes(text);

        // Act
        using var hashMismatch = await restore.Replay(backupPoint, changed, ct);
        var hashMismatchBody = await hashMismatch.Content.ReadAsStringAsync(ct);
        using var unsupported = await restore.Replay(backupPoint, newer, ct);
        var unsupportedBody = await unsupported.Content.ReadAsStringAsync(ct);
        using var withoutBackupPoint = await restore.Replay(null, valid, "application/json", ct);
        using var localBackupPoint = await restore.Replay("2026-11-29T09:00:00.0000000-03:00", valid, "application/json", ct);
        using var notJson = await restore.Replay(DispositionHistoryApiScenario.Instant(backupPoint), valid, "text/plain", ct);
        using var malformed = await restore.Replay(backupPoint, "{\"format\":\"marker-0001\""u8.ToArray(), ct);
        var malformedBody = await malformed.Content.ReadAsStringAsync(ct);

        // Assert
        recorded.StatusCode.ShouldBe(HttpStatusCode.OK);
        hashMismatch.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        hashMismatchBody.ShouldContain("contentSha256", StringComparison.Ordinal);
        hashMismatchBody.ShouldNotContain(targetId, StringComparison.Ordinal);
        unsupported.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        unsupportedBody.ShouldContain("formatVersion", StringComparison.Ordinal);
        withoutBackupPoint.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        localBackupPoint.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        notJson.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
        malformed.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        malformedBody.ShouldNotContain("marker-0001", StringComparison.Ordinal);
        restore.Target.Calls.ShouldBe(0);
        restore.History.Entries.ShouldBeEmpty();
        restore.History.Watermarks.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_replay_refuses_a_file_older_than_the_history_the_database_holds_and_one_that_does_not_cover_the_backup_point()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var source = DispositionHistoryApiScenario.Create();
        await using var ahead = DispositionHistoryApiScenario.Create();
        await using var later = DispositionHistoryApiScenario.Create();
        var occurredAt = source.SeedHistory();
        var completeThrough = occurredAt.AddMinutes(30);
        using var recorded = await source.RecordWatermark(completeThrough, ct);
        using var exported = await source.Export(null, ct);
        var file = await exported.Content.ReadAsByteArrayAsync(ct);
        using var newerWatermark = await ahead.RecordWatermark(completeThrough.AddMinutes(30), ct);

        // Act
        using var older = await ahead.Replay(occurredAt.AddMinutes(-30), file, ct);
        using var uncovered = await later.Replay(completeThrough.AddSeconds(1), file, ct);

        // Assert
        recorded.StatusCode.ShouldBe(HttpStatusCode.OK);
        newerWatermark.StatusCode.ShouldBe(HttpStatusCode.OK);
        older.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        uncovered.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        ahead.Target.Calls.ShouldBe(0);
        ahead.History.Entries.ShouldBeEmpty();
        later.Target.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task A_replay_is_refused_when_the_scanner_rejects_the_file_or_cannot_judge_it()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var source = DispositionHistoryApiScenario.Create();
        await using var rejecting = DispositionHistoryApiScenario.Create(scanner: new TestMalwareScanner { Result = MalwareScanResult.Rejected });
        await using var unavailable = DispositionHistoryApiScenario.Create(scanner: TestMalwareScanner.Throwing(new IOException("clamd refused marker-0001")));
        var occurredAt = source.SeedHistory();
        using var recorded = await source.RecordWatermark(occurredAt.AddHours(1), ct);
        using var exported = await source.Export(null, ct);
        var file = await exported.Content.ReadAsByteArrayAsync(ct);

        // Act
        using var rejected = await rejecting.Replay(occurredAt.AddMinutes(-30), file, ct);
        using var failed = await unavailable.Replay(occurredAt.AddMinutes(-30), file, ct);
        var failedBody = await failed.Content.ReadAsStringAsync(ct);

        // Assert
        recorded.StatusCode.ShouldBe(HttpStatusCode.OK);
        rejected.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        failed.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        failedBody.ShouldNotContain("marker-0001", StringComparison.Ordinal);
        rejecting.Target.Calls.ShouldBe(0);
        unavailable.Target.Calls.ShouldBe(0);
        rejecting.History.Entries.ShouldBeEmpty();
        unavailable.History.Entries.ShouldBeEmpty();
    }
}
