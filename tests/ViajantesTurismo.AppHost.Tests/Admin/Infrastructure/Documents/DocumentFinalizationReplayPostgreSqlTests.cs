using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

/// <summary>
/// Restores file-level copies of an Admin database taken before a revision was finalized and shows what the replay of the
/// authoritative disposition history does with the recorded finalization: it seals the restored draft again when it renders
/// to the recorded content, and otherwise leaves it unfinalized and requires the lineage to be regenerated.
/// </summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, ViajantesTurismo.Admin.Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class DocumentFinalizationReplayPostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task A_revision_finalized_after_the_backup_is_sealed_again_when_the_restored_draft_renders_the_recorded_content()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var audit = DocumentDraftInfrastructureTestData.CreateAuditContext();
        await using var source = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var draft = await source.SeedReviewedDraft(TimeProvider.System.GetUtcNow().UtcDateTime, ct);
        await using var replayed = await source.CaptureBackup(fixture, ct);
        var backupPoint = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds());
        var approved = await source.MutateDocument(DocumentAuditOperation.Approve, draft.Id, audit, default, ct);
        var finalized = await source.MutateDocument(DocumentAuditOperation.Finalize, draft.Id, audit, default, ct);
        var finalizedBy = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds() + 1);
        var recoveryClock = new FakeTimeProvider(finalizedBy + DocumentDispositionLimits.WatermarkSettlingPeriod + TimeSpan.FromMinutes(1));
        await using var sourceHarness = DocumentHoldPostgreSqlHarness.Create(source.ConnectionString, timeProvider: recoveryClock);
        var watermark = await sourceHarness.RecordWatermark(finalizedBy, ct);
        var authoritative = await sourceHarness.ReadHistory(DocumentDispositionHistorySnapshot.StartFor(backupPoint), ct);
        await using var replayHarness = DocumentHoldPostgreSqlHarness.Create(replayed.ConnectionString, timeProvider: recoveryClock);

        // Act
        var restored = await replayed.GetDocumentById(draft.Id, ct);
        var replay = await replayHarness.Replay(backupPoint, authoritative, ct);
        var afterReplay = await replayed.GetDocumentById(draft.Id, ct);
        var replayedArtifact = await replayed.ReadFinalizedArtifactContent(draft.Id, ct);
        var rerun = await replayHarness.Replay(backupPoint, authoritative, ct);
        var sourceRevision = await source.GetDocumentById(draft.Id, ct);
        var sourceArtifact = await source.ReadFinalizedArtifactContent(draft.Id, ct);

        // Assert
        approved.IsSuccess.ShouldBeTrue();
        finalized.IsSuccess.ShouldBeTrue();
        watermark.IsSuccess.ShouldBeTrue();
        sourceRevision.ShouldNotBeNull().IsFinalized.ShouldBeTrue();

        // The history names the revision and its lineage with the digest of the sealed artifact and a fixed reason code.
        var entry = authoritative.Entries.ShouldHaveSingleItem();
        entry.Kind.ShouldBe(DocumentDispositionKind.RevisionFinalized);
        entry.TargetId.ShouldBe(draft.Id);
        entry.DocumentLineageId.ShouldBe(draft.DocumentLineageId);
        entry.ContentSha256.ShouldBe(sourceRevision.FinalizedArtifactSha256);
        entry.ReasonCode.ShouldBe(DocumentDispositionEntry.FinalizationReasonCode);
        entry.ActorId.ShouldBeNull();

        // The restore taken before the finalization brings the revision back unfinalized.
        restored.ShouldNotBeNull().Status.ShouldBe(DocumentStatus.InReview);

        // The replay seals the same bytes with the recorded time, so the restore presents the artifact the source finalized.
        replay.IsSuccess.ShouldBeTrue();
        (replay.Value.Applied, replay.Value.RegenerationRequired).ShouldBe((1, 0));
        afterReplay.ShouldNotBeNull().Status.ShouldBe(DocumentStatus.Finalized);
        (afterReplay.FinalizedAt, afterReplay.FinalizedArtifactSha256, afterReplay.FinalizedArtifactName, afterReplay.FinalizedArtifactLength)
            .ShouldBe((sourceRevision.FinalizedAt, sourceRevision.FinalizedArtifactSha256, sourceRevision.FinalizedArtifactName, sourceRevision.FinalizedArtifactLength));
        replayedArtifact.ShouldNotBeNull().ToArray().ShouldBe(sourceArtifact.ShouldNotBeNull().ToArray());
        rerun.IsSuccess.ShouldBeTrue();
        rerun.Value.Applied.ShouldBe(0);
    }

    [Fact]
    public async Task A_revision_edited_and_finalized_after_the_backup_stays_unfinalized_and_cannot_be_finalized_on_the_restore()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var audit = DocumentDraftInfrastructureTestData.CreateAuditContext();
        await using var source = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var draft = await source.SeedReviewedDraft(TimeProvider.System.GetUtcNow().UtcDateTime, ct);
        await using var replayed = await source.CaptureBackup(fixture, ct);
        var backupPoint = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds());
        var edited = await source.MutateDocument(DocumentAuditOperation.UpdateField, draft.Id, audit, default, ct);
        var approved = await source.MutateDocument(DocumentAuditOperation.Approve, draft.Id, audit, default, ct);
        var finalized = await source.MutateDocument(DocumentAuditOperation.Finalize, draft.Id, audit, default, ct);
        var finalizedBy = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds() + 1);
        var recoveryClock = new FakeTimeProvider(finalizedBy + DocumentDispositionLimits.WatermarkSettlingPeriod + TimeSpan.FromMinutes(1));
        await using var sourceHarness = DocumentHoldPostgreSqlHarness.Create(source.ConnectionString, timeProvider: recoveryClock);
        var watermark = await sourceHarness.RecordWatermark(finalizedBy, ct);
        var authoritative = await sourceHarness.ReadHistory(DocumentDispositionHistorySnapshot.StartFor(backupPoint), ct);
        await using var replayHarness = DocumentHoldPostgreSqlHarness.Create(replayed.ConnectionString, timeProvider: recoveryClock);

        // Act
        var readModelBeforeReplay = await replayed.GetDocumentProjectionById(draft.Id, ct);
        var replay = await replayHarness.Replay(backupPoint, authoritative, ct);
        var afterReplay = await replayed.GetDocumentById(draft.Id, ct);
        var markedLineage = await replayed.GetLineageByDocumentId(draft.Id, ct);
        var readModelAfterReplay = await replayed.GetDocumentProjectionById(draft.Id, ct);
        var sourceReadModel = await source.GetDocumentProjectionById(draft.Id, ct);
        var rerun = await replayHarness.Replay(backupPoint, authoritative, ct);
        var approvedOnRestore = await replayed.MutateDocument(DocumentAuditOperation.Approve, draft.Id, audit, default, ct);
        var finalizedOnRestore = await replayed.MutateDocument(DocumentAuditOperation.Finalize, draft.Id, audit, default, ct);
        var afterAttempt = await replayed.GetDocumentById(draft.Id, ct);

        // Assert
        edited.IsSuccess.ShouldBeTrue();
        approved.IsSuccess.ShouldBeTrue();
        finalized.IsSuccess.ShouldBeTrue();
        watermark.IsSuccess.ShouldBeTrue();

        // The restored draft holds the content from before the edit, so it is never presented as the finalized artifact.
        replay.IsSuccess.ShouldBeTrue();
        (replay.Value.Applied, replay.Value.RegenerationRequired).ShouldBe((0, 1));
        afterReplay.ShouldNotBeNull().IsFinalized.ShouldBeFalse();
        afterReplay.FinalizedAt.ShouldBeNull();
        markedLineage.ShouldNotBeNull().RegenerationRequiredRevisionId.ShouldBe(draft.Id);

        // The document read model tells staff to regenerate, on the restore only and only after the replay marked the lineage.
        readModelBeforeReplay.ShouldNotBeNull().RequiresRegeneration.ShouldBeFalse();
        readModelAfterReplay.ShouldNotBeNull().RequiresRegeneration.ShouldBeTrue();
        sourceReadModel.ShouldNotBeNull().RequiresRegeneration.ShouldBeFalse();
        rerun.IsSuccess.ShouldBeTrue();
        (rerun.Value.Applied, rerun.Value.RegenerationRequired, rerun.Value.AlreadyPresent).ShouldBe((0, 0, 1));

        // The same revision cannot be finalized with other content on the restore; staff must regenerate it.
        approvedOnRestore.IsSuccess.ShouldBeTrue();
        finalizedOnRestore.Status.ShouldBe(ResultStatus.Conflict);
        afterAttempt.ShouldNotBeNull().IsFinalized.ShouldBeFalse();
    }
}
