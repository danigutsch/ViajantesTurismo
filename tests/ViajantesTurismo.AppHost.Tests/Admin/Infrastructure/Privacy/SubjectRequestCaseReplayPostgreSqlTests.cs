using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Privacy;

/// <summary>
/// Restores file-level copies of an Admin database taken before data-subject request cases changed and shows that the
/// replay of the authoritative disposition history brings each case to its recorded state, so a restore does not present
/// an erasure as never requested, never approved or never refused.
/// </summary>
[TestScope(TestScope.Integration)]
public sealed class SubjectRequestCaseReplayPostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    private const string SoleAdmin = "admin-1";
    private const string SecondMember = "admin-2";

    [Fact]
    public async Task Cases_changed_after_the_backup_show_their_recorded_state_after_the_replay()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var source = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var (bookingId, principalId, companionId) = await source.SeedConfirmedDoubleBooking(TimeProvider.System.GetUtcNow().UtcDateTime, ct);
        await using var sourceSession = SubjectRequestPostgreSqlSession.Create(source.ConnectionString);
        await sourceSession.CompleteWithStaffText(bookingId, ct);

        // The restore already holds the opening of this case, so the snapshot must start before it, not at the backup point.
        var snapshotFrom = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds());
        var erasureCaseId = await sourceSession.OpenVerified("Erasure", principalId, ct);
        await using var replayed = await source.CaptureBackup(fixture, ct);
        var backupPoint = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds());
        var erased = await sourceSession.Send(new RequestSubjectErasureCommand(erasureCaseId, SoleAdmin), ct);
        var accessCaseId = await sourceSession.OpenVerified("Access", companionId, ct);
        var exported = await sourceSession.Send(new DeliverSubjectAccessExportCommand(accessCaseId, SoleAdmin), ct);
        var rejectedCaseId = await sourceSession.OpenVerified("Erasure", companionId, ct);
        var rejected = await sourceSession.Send(
            new RejectSubjectRequestCommand(rejectedCaseId, new RejectSubjectRequestDto { ReasonCode = "reason.withdrawn" }, SoleAdmin), ct);
        var changedBy = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds() + 1);
        var recoveryClock = new FakeTimeProvider(changedBy + DocumentDispositionLimits.WatermarkSettlingPeriod + TimeSpan.FromMinutes(1));
        await using var sourceHarness = DocumentHoldPostgreSqlHarness.Create(source.ConnectionString, timeProvider: recoveryClock);
        var watermark = await sourceHarness.RecordWatermark(changedBy, ct);
        var authoritative = await sourceHarness.ReadHistory(DocumentDispositionHistorySnapshot.StartFor(snapshotFrom), ct);
        await using var replayHarness = DocumentHoldPostgreSqlHarness.Create(replayed.ConnectionString, timeProvider: recoveryClock);
        await using var replayedSession = SubjectRequestPostgreSqlSession.Create(replayed.ConnectionString);

        // Act
        var restoredErasure = await replayedSession.Find(erasureCaseId, ct);
        var restoredAccess = await replayedSession.Find(accessCaseId, ct);
        var replay = await replayHarness.Replay(backupPoint, authoritative, ct);
        var replayedErasure = await replayedSession.Find(erasureCaseId, ct);
        var replayedAccess = await replayedSession.Find(accessCaseId, ct);
        var replayedRejected = await replayedSession.Find(rejectedCaseId, ct);
        var (replayedFirstName, _, _) = await replayedSession.ReadSubject(principalId, bookingId, ct);
        var rerun = await replayHarness.Replay(backupPoint, authoritative, ct);
        var sourceErasure = await sourceSession.Find(erasureCaseId, ct);
        var sourceAccess = await sourceSession.Find(accessCaseId, ct);
        var sourceRejected = await sourceSession.Find(rejectedCaseId, ct);

        // Assert
        erased.IsSuccess.ShouldBeTrue();
        exported.IsSuccess.ShouldBeTrue();
        rejected.IsSuccess.ShouldBeTrue();
        watermark.IsSuccess.ShouldBeTrue();

        // The history names each case and its subject. It holds neither the case reference nor the evidence reference. The
        // snapshot starts before the opening that the restore already has.
        var caseEntries = authoritative.Entries.Where(entry => entry.SubjectCustomerId is not null).ToArray();
        caseEntries.Where(entry => entry.TargetId == erasureCaseId).Select(entry => entry.Kind).ShouldBe(
        [
            DocumentDispositionKind.SubjectRequestOpened,
            DocumentDispositionKind.SubjectIdentityVerified,
            DocumentDispositionKind.SubjectErasureRequested,
            DocumentDispositionKind.SubjectErasureCompleted,
        ]);
        caseEntries.Where(entry => entry.TargetId == accessCaseId).Select(entry => entry.Kind).ShouldBe(
        [
            DocumentDispositionKind.SubjectRequestOpened,
            DocumentDispositionKind.SubjectIdentityVerified,
            DocumentDispositionKind.SubjectAccessExportDelivered,
        ]);
        caseEntries.Where(entry => entry.TargetId == rejectedCaseId).Select(entry => entry.Kind).ShouldBe(
        [
            DocumentDispositionKind.SubjectRequestOpened,
            DocumentDispositionKind.SubjectIdentityVerified,
            DocumentDispositionKind.SubjectRequestRejected,
        ]);
        foreach (var entry in caseEntries)
        {
            entry.ActorId.ShouldBe(SoleAdmin);
            entry.SubjectCustomerId.ShouldBe(entry.TargetId == erasureCaseId ? principalId : companionId);
            entry.DocumentLineageId.ShouldBeNull();
            entry.PurposeCode.ShouldBeNull();
            entry.AuthorityReference.ShouldBeNull();
            entry.ReasonCode.ShouldBe(entry.Kind == DocumentDispositionKind.SubjectRequestRejected ? "reason.withdrawn" : null);
        }

        // The restore presents the erasure as verified and never requested, and it lacks the later cases.
        restoredErasure.ShouldNotBeNull().Status.ShouldBe("Verified");
        restoredErasure.ErasureRequestedAt.ShouldBeNull();
        restoredAccess.ShouldBeNull();

        // After the replay each case shows the state, the actors and the times the source recorded.
        replay.IsSuccess.ShouldBeTrue();
        SubjectRequestLifecycle.Of(replayedErasure.ShouldNotBeNull()).ShouldBe(SubjectRequestLifecycle.Of(sourceErasure.ShouldNotBeNull()));
        replayedErasure.Status.ShouldBe("Completed");
        replayedErasure.CaseReference.ShouldBe(sourceErasure.CaseReference);
        replayedFirstName.ShouldBe(Customer.AnonymizedText);
        SubjectRequestLifecycle.Of(replayedAccess.ShouldNotBeNull()).ShouldBe(SubjectRequestLifecycle.Of(sourceAccess.ShouldNotBeNull()));
        replayedAccess.Status.ShouldBe("Completed");
        (replayedAccess.ExportDeliveryCount, replayedAccess.LastExportedAt).ShouldBe((1, sourceAccess.LastExportedAt));
        SubjectRequestLifecycle.Of(replayedRejected.ShouldNotBeNull()).ShouldBe(SubjectRequestLifecycle.Of(sourceRejected.ShouldNotBeNull()));
        replayedRejected.Status.ShouldBe("Rejected");
        rerun.IsSuccess.ShouldBeTrue();
        rerun.Value.Applied.ShouldBe(0);
    }

    [Fact]
    public async Task An_erasure_requested_after_the_backup_waits_for_the_second_member_again_after_the_replay()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var source = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var (bookingId, principalId, _) = await source.SeedConfirmedDoubleBooking(TimeProvider.System.GetUtcNow().UtcDateTime, ct);
        await using var sourceSession = SubjectRequestPostgreSqlSession.Create(source.ConnectionString);
        await sourceSession.CompleteWithNotes(bookingId, ct);
        await using (var staff = DocumentHoldPostgreSqlHarness.Create(source.ConnectionString))
        {
            await staff.SeedStaff([SoleAdmin, SecondMember], ct);
        }

        await using var replayed = await source.CaptureBackup(fixture, ct);
        var backupPoint = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds());
        var caseId = await sourceSession.OpenVerified("Erasure", principalId, ct);
        var requested = await sourceSession.Send(new RequestSubjectErasureCommand(caseId, SoleAdmin), ct);
        var requestedBy = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds() + 1);
        var recoveryClock = new FakeTimeProvider(requestedBy + DocumentDispositionLimits.WatermarkSettlingPeriod + TimeSpan.FromMinutes(1));
        await using var sourceHarness = DocumentHoldPostgreSqlHarness.Create(source.ConnectionString, timeProvider: recoveryClock);
        var watermark = await sourceHarness.RecordWatermark(requestedBy, ct);
        var authoritative = await sourceHarness.ReadHistory(DocumentDispositionHistorySnapshot.StartFor(backupPoint), ct);
        await using var replayHarness = DocumentHoldPostgreSqlHarness.Create(replayed.ConnectionString, timeProvider: recoveryClock);
        await using var replayedSession = SubjectRequestPostgreSqlSession.Create(replayed.ConnectionString);

        // Act
        var restored = await replayedSession.Find(caseId, ct);
        var replay = await replayHarness.Replay(backupPoint, authoritative, ct);
        var pending = await replayedSession.Find(caseId, ct);
        var sourcePending = await sourceSession.Find(caseId, ct);
        var ownApproval = await replayedSession.Send(new ApproveSubjectErasureCommand(caseId, SoleAdmin), ct);
        var secondApproval = await replayedSession.Send(new ApproveSubjectErasureCommand(caseId, SecondMember), ct);
        var approved = await replayedSession.Find(caseId, ct);
        var (firstName, _, notes) = await replayedSession.ReadSubject(principalId, bookingId, ct);

        // Assert
        requested.IsSuccess.ShouldBeTrue();
        watermark.IsSuccess.ShouldBeTrue();
        restored.ShouldBeNull();
        replay.IsSuccess.ShouldBeTrue();
        SubjectRequestLifecycle.Of(pending.ShouldNotBeNull()).ShouldBe(SubjectRequestLifecycle.Of(sourcePending.ShouldNotBeNull()));
        pending.Status.ShouldBe("AwaitingErasureApproval");
        (pending.ErasureRequestedBy, pending.ErasureRequestActiveStaffCount).ShouldBe((SoleAdmin, 2));

        // The history holds no reference to the restricted records, so a case the replay opened shows a placeholder that names it.
        pending.CaseReference.ShouldBe(SubjectRequestCase.RestoredCaseReference(caseId));
        pending.ReceivedAt.ShouldBe(pending.OpenedAt);
        pending.VerificationReference.ShouldBeNull();

        // The restored request keeps the staffing rule it was requested under.
        ownApproval.Status.ShouldBe(ResultStatus.Conflict);
        secondApproval.IsSuccess.ShouldBeTrue();
        approved.ShouldNotBeNull().Status.ShouldBe("Completed");
        firstName.ShouldBe(Customer.AnonymizedText);
        notes.ShouldBeNull();
    }
}
