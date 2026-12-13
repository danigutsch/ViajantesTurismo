using SharedKernel.DocumentWorkflow;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

/// <summary>
/// Restores file-level copies of an Admin database taken before a finalized revision was voided and shows what the replay
/// of the authoritative disposition history does with the recorded void: the copy brings the revision back finalized, a
/// watermark that ends before the void leaves it, and the covering replay voids it again with the recorded reason and time.
/// </summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, ViajantesTurismo.Admin.Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class DocumentVoidReplayPostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task A_revision_voided_after_the_backup_is_voided_again_by_the_replay_once_the_watermark_covers_it()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var audit = DocumentInfrastructureTestData.CreateAuditContext();
        await using var source = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var beforeFinalization = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds());
        var document = await source.SeedReviewedDocument(TimeProvider.System.GetUtcNow(), ct);
        var draft = document.Latest();
        var approved = await source.MutateDocument(DocumentAuditOperation.Approve, draft.Id, audit, default, ct);
        var finalized = await source.MutateDocument(DocumentAuditOperation.Finalize, draft.Id, audit, default, ct);
        await using var replayed = await source.CaptureBackup(fixture, ct);
        var backupPoint = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds());
        var voided = await source.MutateDocument(DocumentAuditOperation.Void, draft.Id, audit, DocumentVoidReason.AdministrativeVoid, ct);
        var voidedBy = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds() + 1);
        var recoveryClock = new FakeTimeProvider(voidedBy + DocumentDispositionLimits.WatermarkSettlingPeriod + TimeSpan.FromMinutes(1));
        await using var sourceHarness = DocumentHoldPostgreSqlHarness.Create(source.ConnectionString, timeProvider: recoveryClock);
        // The restore already holds the finalization entry, so the snapshot starts before that entry, not at the backup point.
        var since = DocumentDispositionHistorySnapshot.StartFor(beforeFinalization);
        var earlyWatermark = await sourceHarness.RecordWatermark(backupPoint, ct);
        var beforeVoid = await sourceHarness.ReadHistory(since, ct);
        var watermark = await sourceHarness.RecordWatermark(voidedBy, ct);
        var authoritative = await sourceHarness.ReadHistory(since, ct);
        await using var replayHarness = DocumentHoldPostgreSqlHarness.Create(replayed.ConnectionString, timeProvider: recoveryClock);

        // Act
        var restored = await replayed.GetRevision(draft.Id, ct);
        var downloadable = await replayed.ReadFinalizedArtifactContent(draft.Id, ct);
        var uncovered = await replayHarness.Replay(backupPoint, beforeVoid, ct);
        var afterUncovered = await replayed.GetRevision(draft.Id, ct);
        var replay = await replayHarness.Replay(backupPoint, authoritative, ct);
        var afterReplay = await replayed.GetRevision(draft.Id, ct);
        var afterReplayDownload = await replayed.ReadFinalizedArtifactContent(draft.Id, ct);
        var rerun = await replayHarness.Replay(backupPoint, authoritative, ct);
        var sourceRevision = await source.GetRevision(draft.Id, ct);

        // Assert
        approved.IsSuccess.ShouldBeTrue();
        finalized.IsSuccess.ShouldBeTrue();
        voided.IsSuccess.ShouldBeTrue();
        earlyWatermark.IsSuccess.ShouldBeTrue();
        watermark.IsSuccess.ShouldBeTrue();
        sourceRevision.ShouldNotBeNull().Status.ShouldBe(DocumentLifecycleStatus.Voided);

        // The history names the revision and its lineage with the reason code and the time of the void, and nothing else.
        var entry = authoritative.Entries.Where(candidate => candidate.Kind == DocumentDispositionKind.RevisionVoided).ShouldHaveSingleItem();
        entry.TargetId.ShouldBe(draft.Id);
        entry.DocumentLineageId.ShouldBe(document.Id);
        entry.ReasonCode.ShouldBe("AdministrativeVoid");
        entry.OccurredAt.ShouldBe(sourceRevision.UpdatedAt);
        entry.ActorId.ShouldBeNull();
        entry.ContentSha256.ShouldBeNull();

        // The restore taken before the void brings the revision back finalized and downloadable.
        restored.ShouldNotBeNull().Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        downloadable.ShouldNotBeNull();

        // A watermark that ends before the void leaves it unapplied.
        uncovered.IsSuccess.ShouldBeTrue();
        uncovered.Value.Applied.ShouldBe(0);
        uncovered.Value.BeyondWatermark.ShouldBeGreaterThanOrEqualTo(1);
        afterUncovered.ShouldNotBeNull().Status.ShouldBe(DocumentLifecycleStatus.Finalized);

        // The covering replay voids the revision with the reason and the time the source recorded.
        replay.IsSuccess.ShouldBeTrue();
        replay.Value.Applied.ShouldBe(1);
        afterReplay.ShouldNotBeNull().Status.ShouldBe(DocumentLifecycleStatus.Voided);
        (afterReplay.VoidReason, afterReplay.UpdatedAt, afterReplay.FinalizedAt, afterReplay.Artifact)
            .ShouldBe((sourceRevision.VoidReason, sourceRevision.UpdatedAt, sourceRevision.FinalizedAt, sourceRevision.Artifact));
        afterReplayDownload.ShouldBeNull();
        rerun.IsSuccess.ShouldBeTrue();
        rerun.Value.Applied.ShouldBe(0);
    }

    [Fact]
    public async Task A_revision_finalized_and_voided_after_the_backup_is_sealed_and_then_voided_on_the_restore()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var audit = DocumentInfrastructureTestData.CreateAuditContext();
        await using var source = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var document = await source.SeedReviewedDocument(TimeProvider.System.GetUtcNow(), ct);
        var draft = document.Latest();
        await using var replayed = await source.CaptureBackup(fixture, ct);
        var backupPoint = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds());
        var approved = await source.MutateDocument(DocumentAuditOperation.Approve, draft.Id, audit, default, ct);
        var finalized = await source.MutateDocument(DocumentAuditOperation.Finalize, draft.Id, audit, default, ct);
        var voided = await source.MutateDocument(DocumentAuditOperation.Void, draft.Id, audit, DocumentVoidReason.AdministrativeVoid, ct);
        var voidedBy = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds() + 1);
        var recoveryClock = new FakeTimeProvider(voidedBy + DocumentDispositionLimits.WatermarkSettlingPeriod + TimeSpan.FromMinutes(1));
        await using var sourceHarness = DocumentHoldPostgreSqlHarness.Create(source.ConnectionString, timeProvider: recoveryClock);
        var watermark = await sourceHarness.RecordWatermark(voidedBy, ct);
        var authoritative = await sourceHarness.ReadHistory(DocumentDispositionHistorySnapshot.StartFor(backupPoint), ct);
        await using var replayHarness = DocumentHoldPostgreSqlHarness.Create(replayed.ConnectionString, timeProvider: recoveryClock);

        // Act
        var restored = await replayed.GetRevision(draft.Id, ct);
        var replay = await replayHarness.Replay(backupPoint, authoritative, ct);
        var afterReplay = await replayed.GetRevision(draft.Id, ct);
        var reloaded = await replayed.GetDocument(draft.Id, ct);
        var sourceRevision = await source.GetRevision(draft.Id, ct);

        // Assert
        approved.IsSuccess.ShouldBeTrue();
        finalized.IsSuccess.ShouldBeTrue();
        voided.IsSuccess.ShouldBeTrue();
        watermark.IsSuccess.ShouldBeTrue();
        authoritative.Entries.Select(entry => entry.Kind).Order().ToArray()
            .ShouldBe([DocumentDispositionKind.RevisionFinalized, DocumentDispositionKind.RevisionVoided]);
        restored.ShouldNotBeNull().Status.ShouldBe(DocumentLifecycleStatus.InReview);

        // The replay seals the revision as the source did and then voids it, so the restore never presents it as issued.
        replay.IsSuccess.ShouldBeTrue();
        (replay.Value.Applied, replay.Value.RegenerationRequired).ShouldBe((2, 0));
        sourceRevision.ShouldNotBeNull().Status.ShouldBe(DocumentLifecycleStatus.Voided);
        afterReplay.ShouldNotBeNull().Status.ShouldBe(DocumentLifecycleStatus.Voided);
        (afterReplay.VoidReason, afterReplay.UpdatedAt, afterReplay.FinalizedAt, afterReplay.Artifact)
            .ShouldBe((sourceRevision.VoidReason, sourceRevision.UpdatedAt, sourceRevision.FinalizedAt, sourceRevision.Artifact));
        reloaded.ShouldNotBeNull().Lineage.RequiresRegeneration.ShouldBeFalse();
    }
}
