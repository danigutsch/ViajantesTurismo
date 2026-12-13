using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

/// <summary>
/// Restores file-level copies of an Admin database taken at a backup point and shows that the replay of the authoritative
/// disposition history brings the hold release requests to the source's state: a request proposed later is pending again,
/// a withdrawn request is removed and an approved request is decided as recorded.
/// </summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, ViajantesTurismo.Admin.Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class DocumentHoldReleaseRequestReplayPostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    private const string Requester = "actor-0001";
    private const string SecondMember = "actor-0002";

    [Fact]
    public async Task A_release_request_proposed_after_the_backup_is_pending_again_after_the_replay()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var backupPoint = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().AddMinutes(-5).ToUnixTimeSeconds());
        var proposedAt = backupPoint.AddMinutes(1);
        var recoveryAt = proposedAt + DocumentDispositionLimits.WatermarkSettlingPeriod + TimeSpan.FromMinutes(1);
        var lineage = DocumentDraftInfrastructureTestData.CreateLineage(backupPoint.UtcDateTime.AddDays(-1));
        var documentId = lineage.Revisions.ShouldHaveSingleItem().Id;
        await using var source = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await source.Seed(lineage);
        var sourceClock = new FakeTimeProvider(backupPoint);
        await using var sourceHarness = DocumentHoldPostgreSqlHarness.Create(source.ConnectionString, timeProvider: sourceClock);
        await sourceHarness.SeedStaff([Requester, SecondMember], ct);
        var holdId = await sourceHarness.Place(documentId, ct);
        await using var replayed = await source.CaptureBackup(fixture, ct);
        sourceClock.CurrentInstant = proposedAt;
        var proposed = await sourceHarness.TryRelease(documentId, holdId, Requester, ct);
        sourceClock.CurrentInstant = recoveryAt;
        var watermark = await sourceHarness.RecordWatermark(proposedAt, ct);
        var authoritative = await sourceHarness.ReadHistory(DocumentDispositionHistorySnapshot.StartFor(backupPoint), ct);
        await using var replayHarness = DocumentHoldPostgreSqlHarness.Create(replayed.ConnectionString, timeProvider: new FakeTimeProvider(recoveryAt));

        // Act
        var restoredRequests = await replayHarness.ReadReleaseRequests(ct);
        var replay = await replayHarness.Replay(backupPoint, authoritative, ct);
        var replayedRequests = await replayHarness.ReadReleaseRequests(ct);
        var replayedHold = await replayHarness.Get(documentId, holdId, ct);
        var rerun = await replayHarness.Replay(backupPoint, authoritative, ct);
        var sourceRequests = await sourceHarness.ReadReleaseRequests(ct);
        var approvedOnRestore = await replayHarness.TryApproveRelease(documentId, holdId, SecondMember, ct);

        // Assert
        proposed.IsSuccess.ShouldBeTrue();
        watermark.IsSuccess.ShouldBeTrue();
        restoredRequests.ShouldBeEmpty();
        replay.IsSuccess.ShouldBeTrue();
        var pending = sourceRequests.ShouldHaveSingleItem();
        (pending.HoldId, pending.ProposedBy, pending.ProposedAt, pending.RequestActiveStaffCount, pending.ApprovedAt)
            .ShouldBe((holdId, Requester, proposedAt, 2, null));
        replayedRequests.ShouldBe(sourceRequests);
        replayedHold.Value.PendingRelease.ShouldNotBeNull().ProposedBy.ShouldBe(Requester);
        replayedHold.Value.IsRestraining.ShouldBeTrue();
        rerun.Value.Applied.ShouldBe(0);

        // The restored request is a working request: the second member can approve it on the restore.
        approvedOnRestore.IsSuccess.ShouldBeTrue();
        approvedOnRestore.Value.IsReleased.ShouldBeTrue();
    }

    [Fact]
    public async Task A_release_request_withdrawn_after_the_backup_is_removed_by_the_replay()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var backupPoint = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().AddMinutes(-5).ToUnixTimeSeconds());
        var placedAt = backupPoint.AddMinutes(-1);
        var withdrawnAt = backupPoint.AddMinutes(1);
        var recoveryAt = withdrawnAt + DocumentDispositionLimits.WatermarkSettlingPeriod + TimeSpan.FromMinutes(1);
        var lineage = DocumentDraftInfrastructureTestData.CreateLineage(backupPoint.UtcDateTime.AddDays(-1));
        var documentId = lineage.Revisions.ShouldHaveSingleItem().Id;
        await using var source = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await source.Seed(lineage);
        var sourceClock = new FakeTimeProvider(placedAt);
        await using var sourceHarness = DocumentHoldPostgreSqlHarness.Create(source.ConnectionString, timeProvider: sourceClock);
        await sourceHarness.SeedStaff([Requester, SecondMember], ct);
        var holdId = await sourceHarness.Place(documentId, ct);
        var proposed = await sourceHarness.TryRelease(documentId, holdId, Requester, ct);
        await using var replayed = await source.CaptureBackup(fixture, ct);
        sourceClock.CurrentInstant = withdrawnAt;
        var withdrawn = await sourceHarness.TryWithdrawRelease(documentId, holdId, SecondMember, ct);
        sourceClock.CurrentInstant = recoveryAt;
        var watermark = await sourceHarness.RecordWatermark(withdrawnAt, ct);
        var authoritative = await sourceHarness.ReadHistory(DocumentDispositionHistorySnapshot.StartFor(placedAt), ct);
        await using var replayHarness = DocumentHoldPostgreSqlHarness.Create(replayed.ConnectionString, timeProvider: new FakeTimeProvider(recoveryAt));

        // Act
        var restoredRequests = await replayHarness.ReadReleaseRequests(ct);
        var replay = await replayHarness.Replay(backupPoint, authoritative, ct);
        var replayedRequests = await replayHarness.ReadReleaseRequests(ct);
        var replayedHold = await replayHarness.Get(documentId, holdId, ct);
        var rerun = await replayHarness.Replay(backupPoint, authoritative, ct);
        var sourceRequests = await sourceHarness.ReadReleaseRequests(ct);
        var requestedAgainOnRestore = await replayHarness.TryRelease(documentId, holdId, SecondMember, ct);

        // Assert
        proposed.IsSuccess.ShouldBeTrue();
        withdrawn.IsSuccess.ShouldBeTrue();
        watermark.IsSuccess.ShouldBeTrue();
        restoredRequests.ShouldHaveSingleItem().ProposedBy.ShouldBe(Requester);
        replay.IsSuccess.ShouldBeTrue();
        sourceRequests.ShouldBeEmpty();
        replayedRequests.ShouldBeEmpty();
        replayedHold.Value.PendingRelease.ShouldBeNull();
        replayedHold.Value.IsRestraining.ShouldBeTrue();
        rerun.Value.Applied.ShouldBe(0);

        // The hold stays in effect and takes a new request, as on the source.
        requestedAgainOnRestore.IsSuccess.ShouldBeTrue();
        requestedAgainOnRestore.Value.IsReleased.ShouldBeFalse();
    }

    [Fact]
    public async Task A_withdrawn_and_a_newly_approved_request_after_the_backup_leave_the_restore_with_the_sources_requests()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var backupPoint = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().AddMinutes(-5).ToUnixTimeSeconds());
        var placedAt = backupPoint.AddMinutes(-1);
        var withdrawnAt = backupPoint.AddMinutes(1);
        var proposedAgainAt = withdrawnAt.AddMinutes(1);
        var approvedAt = proposedAgainAt.AddMinutes(1);
        var recoveryAt = approvedAt + DocumentDispositionLimits.WatermarkSettlingPeriod + TimeSpan.FromMinutes(1);
        var held = DocumentDraftInfrastructureTestData.CreateLineage(backupPoint.UtcDateTime.AddDays(-1));
        var soleReleased = DocumentDraftInfrastructureTestData.CreateLineage(backupPoint.UtcDateTime.AddDays(-1));
        var heldDocument = held.Revisions.ShouldHaveSingleItem().Id;
        var soleDocument = soleReleased.Revisions.ShouldHaveSingleItem().Id;
        await using var source = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await source.Seed(held, soleReleased);
        var sourceClock = new FakeTimeProvider(placedAt);
        await using var sourceHarness = DocumentHoldPostgreSqlHarness.Create(source.ConnectionString, timeProvider: sourceClock);
        var soleHold = await sourceHarness.Place(soleDocument, ct);
        var holdId = await sourceHarness.Place(heldDocument, ct);
        await using var soleAdminBackup = await source.CaptureBackup(fixture, ct);
        await sourceHarness.SeedStaff([Requester, SecondMember], ct);
        var firstProposal = await sourceHarness.TryRelease(heldDocument, holdId, Requester, ct);
        await using var replayed = await source.CaptureBackup(fixture, ct);
        sourceClock.CurrentInstant = withdrawnAt;
        var withdrawn = await sourceHarness.TryWithdrawRelease(heldDocument, holdId, Requester, ct);
        sourceClock.CurrentInstant = proposedAgainAt;
        var secondProposal = await sourceHarness.TryRelease(heldDocument, holdId, SecondMember, ct);
        sourceClock.CurrentInstant = approvedAt;
        var approved = await sourceHarness.TryApproveRelease(heldDocument, holdId, Requester, ct);
        sourceClock.CurrentInstant = recoveryAt;
        var watermark = await sourceHarness.RecordWatermark(approvedAt, ct);
        var authoritative = await sourceHarness.ReadHistory(DocumentDispositionHistorySnapshot.StartFor(placedAt), ct);
        await using var replayHarness = DocumentHoldPostgreSqlHarness.Create(replayed.ConnectionString, timeProvider: new FakeTimeProvider(recoveryAt));

        // A second source releases a hold as the sole Admin after its own backup, in one command.
        var soleClock = new FakeTimeProvider(withdrawnAt);
        await using var soleSource = await soleAdminBackup.CaptureBackup(fixture, ct);
        await using var soleSourceHarness = DocumentHoldPostgreSqlHarness.Create(soleSource.ConnectionString, timeProvider: soleClock);
        await soleSourceHarness.Release(soleDocument, soleHold, ct);
        soleClock.CurrentInstant = recoveryAt;
        _ = await soleSourceHarness.RecordWatermark(withdrawnAt, ct);
        var soleAuthoritative = await soleSourceHarness.ReadHistory(DocumentDispositionHistorySnapshot.StartFor(placedAt), ct);
        await using var soleReplayHarness = DocumentHoldPostgreSqlHarness.Create(soleAdminBackup.ConnectionString, timeProvider: new FakeTimeProvider(recoveryAt));

        // Act
        var replay = await replayHarness.Replay(backupPoint, authoritative, ct);
        var replayedRequests = await replayHarness.ReadReleaseRequests(ct);
        var replayedHolds = await replayHarness.ReadHolds(ct);
        var sourceRequests = await sourceHarness.ReadReleaseRequests(ct);
        var sourceHolds = await sourceHarness.ReadHolds(ct);
        var rerun = await replayHarness.Replay(backupPoint, authoritative, ct);
        var soleReplay = await soleReplayHarness.Replay(backupPoint, soleAuthoritative, ct);
        var soleReplayedRequests = await soleReplayHarness.ReadReleaseRequests(ct);
        var soleSourceRequests = await soleSourceHarness.ReadReleaseRequests(ct);
        var soleReplayedHolds = await soleReplayHarness.ReadHolds(ct);

        // Assert
        firstProposal.IsSuccess.ShouldBeTrue();
        withdrawn.IsSuccess.ShouldBeTrue();
        secondProposal.IsSuccess.ShouldBeTrue();
        approved.IsSuccess.ShouldBeTrue();
        watermark.IsSuccess.ShouldBeTrue();
        replay.IsSuccess.ShouldBeTrue();
        var decided = sourceRequests.ShouldHaveSingleItem();
        (decided.ProposedBy, decided.ProposedAt, decided.RequestActiveStaffCount, decided.ApprovedBy, decided.ApprovedAt, decided.ApprovalActiveStaffCount)
            .ShouldBe((SecondMember, proposedAgainAt, 2, Requester, approvedAt, 2));
        replayedRequests.ShouldBe(sourceRequests);
        replayedHolds.ShouldBe(sourceHolds);
        sourceHolds.ShouldContain((holdId, true));
        rerun.Value.Applied.ShouldBe(0);

        // The sole Admin's release restores its request as decided at once, with the staff count it used.
        soleReplay.IsSuccess.ShouldBeTrue();
        var soleRequest = soleSourceRequests.ShouldHaveSingleItem();
        (soleRequest.HoldId, soleRequest.RequestActiveStaffCount, soleRequest.ApprovalActiveStaffCount).ShouldBe((soleHold, 1, 1));
        soleRequest.ApprovedBy.ShouldBe(soleRequest.ProposedBy);
        soleReplayedRequests.ShouldBe(soleSourceRequests);
        soleReplayedHolds.ShouldContain((soleHold, true));
    }

    [Fact]
    public async Task Holds_placed_after_the_backup_are_replayed_with_their_pending_and_decided_release_requests()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var backupPoint = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().AddMinutes(-5).ToUnixTimeSeconds());
        var placedAt = backupPoint.AddMinutes(1);
        var proposedAt = placedAt.AddMinutes(1);
        var approvedAt = proposedAt.AddMinutes(1);
        var recoveryAt = approvedAt + DocumentDispositionLimits.WatermarkSettlingPeriod + TimeSpan.FromMinutes(1);
        var released = DocumentDraftInfrastructureTestData.CreateLineage(backupPoint.UtcDateTime.AddDays(-1));
        var pending = DocumentDraftInfrastructureTestData.CreateLineage(backupPoint.UtcDateTime.AddDays(-1));
        var releasedDocument = released.Revisions.ShouldHaveSingleItem().Id;
        var pendingDocument = pending.Revisions.ShouldHaveSingleItem().Id;
        await using var source = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await source.Seed(released, pending);
        var sourceClock = new FakeTimeProvider(backupPoint);
        await using var sourceHarness = DocumentHoldPostgreSqlHarness.Create(source.ConnectionString, timeProvider: sourceClock);
        await sourceHarness.SeedStaff([Requester, SecondMember], ct);
        await using var replayed = await source.CaptureBackup(fixture, ct);
        sourceClock.CurrentInstant = placedAt;
        var releasedHold = await sourceHarness.Place(releasedDocument, ct);
        var pendingHold = await sourceHarness.Place(pendingDocument, ct);
        sourceClock.CurrentInstant = proposedAt;
        var firstProposal = await sourceHarness.TryRelease(releasedDocument, releasedHold, Requester, ct);
        var secondProposal = await sourceHarness.TryRelease(pendingDocument, pendingHold, SecondMember, ct);
        sourceClock.CurrentInstant = approvedAt;
        var approved = await sourceHarness.TryApproveRelease(releasedDocument, releasedHold, SecondMember, ct);
        sourceClock.CurrentInstant = recoveryAt;
        var watermark = await sourceHarness.RecordWatermark(approvedAt, ct);
        var authoritative = await sourceHarness.ReadHistory(DocumentDispositionHistorySnapshot.StartFor(backupPoint), ct);
        await using var replayHarness = DocumentHoldPostgreSqlHarness.Create(replayed.ConnectionString, timeProvider: new FakeTimeProvider(recoveryAt));

        // Act
        var replay = await replayHarness.Replay(backupPoint, authoritative, ct);
        var replayedHolds = await replayHarness.ReadHolds(ct);
        var replayedRequests = await replayHarness.ReadReleaseRequests(ct);
        var sourceHolds = await sourceHarness.ReadHolds(ct);
        var sourceRequests = await sourceHarness.ReadReleaseRequests(ct);
        var rerun = await replayHarness.Replay(backupPoint, authoritative, ct);

        // Assert
        firstProposal.IsSuccess.ShouldBeTrue();
        secondProposal.IsSuccess.ShouldBeTrue();
        approved.IsSuccess.ShouldBeTrue();
        watermark.IsSuccess.ShouldBeTrue();
        replay.IsSuccess.ShouldBeTrue();
        sourceHolds.Order().ToArray().ShouldBe(new[] { (releasedHold, true), (pendingHold, false) }.Order().ToArray());
        replayedHolds.ShouldBe(sourceHolds);
        sourceRequests.Select(request => (request.HoldId, request.ApprovedBy)).Order().ToArray()
            .ShouldBe(new[] { (releasedHold, (string?)SecondMember), (pendingHold, null) }.Order().ToArray());
        replayedRequests.ShouldBe(sourceRequests);
        rerun.Value.Applied.ShouldBe(0);
    }
}
