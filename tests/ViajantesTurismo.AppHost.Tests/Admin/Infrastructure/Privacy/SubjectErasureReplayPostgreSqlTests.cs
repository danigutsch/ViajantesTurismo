using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Privacy;

/// <summary>
/// Restores file-level copies of an Admin database taken before an approved erasure and shows that the restore brings the
/// subject's personal data back until the replay of the authoritative disposition history, bounded by its completeness
/// watermark, erases it again.
/// </summary>
[TestScope(TestScope.Integration)]
public sealed class SubjectErasureReplayPostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task An_erasure_after_the_backup_is_applied_again_by_the_replay_once_the_watermark_covers_it()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var source = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var seededAt = TimeProvider.System.GetUtcNow().UtcDateTime;
        var (bookingId, principalId, companionId) = await source.SeedConfirmedDoubleBooking(seededAt, ct);
        await using var sourceSession = SubjectRequestPostgreSqlSession.Create(source.ConnectionString);
        var document = SubjectRequestPostgreSqlTestData.FinalizedDocumentWithDraft(seededAt, bookingId);
        await sourceSession.Seed(document, ct);
        var finalizedId = document.Lineage.Revisions.Where(revision => revision.IsFinalized).ShouldHaveSingleItem().Id;
        await sourceSession.CompleteWithStaffText(bookingId, ct);
        await using var replayed = await source.CaptureBackup(fixture, ct);
        var backupPoint = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds());
        var caseId = await sourceSession.OpenVerified("Erasure", principalId, ct);
        var erased = await sourceSession.Send(new RequestSubjectErasureCommand(caseId, "admin-1"), ct);
        var erasedBy = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds() + 1);
        var recoveryClock = new FakeTimeProvider(erasedBy + DocumentDispositionLimits.WatermarkSettlingPeriod + TimeSpan.FromMinutes(1));
        await using var sourceHarness = DocumentHoldPostgreSqlHarness.Create(source.ConnectionString, timeProvider: recoveryClock);
        var since = DocumentDispositionHistorySnapshot.StartFor(backupPoint);
        var earlyWatermark = await sourceHarness.RecordWatermark(backupPoint, ct);
        var beforeErasure = await sourceHarness.ReadHistory(since, ct);
        var watermark = await sourceHarness.RecordWatermark(erasedBy, ct);
        var authoritative = await sourceHarness.ReadHistory(since, ct);
        await using var replayHarness = DocumentHoldPostgreSqlHarness.Create(replayed.ConnectionString, timeProvider: recoveryClock);
        await using var replayedSession = SubjectRequestPostgreSqlSession.Create(replayed.ConnectionString);

        // Act
        var restored = await replayedSession.ReadSubject(principalId, bookingId, ct);
        var (_, restoredDiscountReason) = await replayedSession.ReadDiscount(bookingId, ct);
        var restoredDocuments = await replayedSession.Locate(principalId, ct);
        var uncovered = await replayHarness.Replay(backupPoint, beforeErasure, ct);
        var afterUncovered = await replayedSession.ReadSubject(principalId, bookingId, ct);
        var replay = await replayHarness.Replay(backupPoint, authoritative, ct);
        var afterReplay = await replayedSession.ReadSubject(principalId, bookingId, ct);
        var replayedDiscount = await replayedSession.ReadDiscount(bookingId, ct);
        var replayedDocuments = await replayedSession.Locate(principalId, ct);
        var (companionFirstName, companionAnonymizedAt, _) = await replayedSession.ReadSubject(companionId, bookingId, ct);
        var rerun = await replayHarness.Replay(backupPoint, authoritative, ct);
        var sourceSubject = await sourceSession.ReadSubject(principalId, bookingId, ct);
        var sourceDiscount = await sourceSession.ReadDiscount(bookingId, ct);

        // Assert
        erased.IsSuccess.ShouldBeTrue();
        earlyWatermark.IsSuccess.ShouldBeTrue();
        watermark.IsSuccess.ShouldBeTrue();
        sourceSubject.FirstName.ShouldBe(Customer.AnonymizedText);
        sourceSubject.Notes.ShouldBeNull();
        sourceDiscount.Reason.ShouldBeNull();

        // The history names the customer and the booking with a fixed reason code and nothing else.
        authoritative.Entries.Where(entry => entry.Kind != DocumentDispositionKind.DraftRevisionErased && entry.SubjectCustomerId is null)
            .OrderBy(entry => entry.Kind)
            .Select(entry => (entry.Kind, entry.TargetId, entry.ReasonCode, entry.DocumentLineageId, entry.ActorId, entry.OccurredAt))
            .ToArray()
            .ShouldBe(
            [
                (DocumentDispositionKind.CustomerAnonymized, principalId, DocumentDispositionEntry.SubjectErasureReasonCode, null, null, sourceSubject.AnonymizedAt.ShouldNotBeNull()),
                (DocumentDispositionKind.BookingStaffTextErased, bookingId, DocumentDispositionEntry.SubjectErasureReasonCode, null, null, sourceSubject.AnonymizedAt.ShouldNotBeNull()),
            ]);
        authoritative.Entries.Count(entry => entry.SubjectCustomerId is null).ShouldBe(3);

        // The restore taken before the erasure brings the personal data, the staff text and the erased draft back.
        restored.FirstName.ShouldNotBe(Customer.AnonymizedText);
        restored.AnonymizedAt.ShouldBeNull();
        restored.Notes.ShouldBe("Synthetic staff note");
        restoredDiscountReason.ShouldBe("Synthetic discount reason");
        restoredDocuments.Documents.Count.ShouldBe(2);

        // A watermark that ends before the erasure leaves it unapplied and counted.
        uncovered.IsSuccess.ShouldBeTrue();
        uncovered.Value.Applied.ShouldBe(0);
        uncovered.Value.BeyondWatermark.ShouldBe(authoritative.Entries.Count);
        afterUncovered.ShouldBe(restored);

        // The covering replay erases the subject again, exactly as the source did, and keeps the other traveler.
        replay.IsSuccess.ShouldBeTrue();
        afterReplay.ShouldBe(sourceSubject);
        replayedDiscount.ShouldBe(sourceDiscount);
        replayedDocuments.Documents.ShouldHaveSingleItem().DocumentId.ShouldBe(finalizedId);
        companionAnonymizedAt.ShouldBeNull();
        companionFirstName.ShouldNotBe(Customer.AnonymizedText);
        rerun.Value.Applied.ShouldBe(0);
        rerun.Value.AlreadyPresent.ShouldBe(authoritative.Entries.Count);
    }

    [Fact]
    public async Task Notes_that_staff_cleared_before_the_erasure_do_not_come_back_with_the_restore()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var source = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        var seededAt = TimeProvider.System.GetUtcNow().UtcDateTime;
        var (bookingId, principalId, _) = await source.SeedConfirmedDoubleBooking(seededAt, ct);
        await using var sourceSession = SubjectRequestPostgreSqlSession.Create(source.ConnectionString);
        await sourceSession.CompleteWithNotes(bookingId, ct);
        await using var replayed = await source.CaptureBackup(fixture, ct);
        var backupPoint = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds());
        await sourceSession.ClearNotes(bookingId, ct);
        var caseId = await sourceSession.OpenVerified("Erasure", principalId, ct);
        var erased = await sourceSession.Send(new RequestSubjectErasureCommand(caseId, "admin-1"), ct);
        var erasedBy = DateTimeOffset.FromUnixTimeSeconds(TimeProvider.System.GetUtcNow().ToUnixTimeSeconds() + 1);
        var recoveryClock = new FakeTimeProvider(erasedBy + DocumentDispositionLimits.WatermarkSettlingPeriod + TimeSpan.FromMinutes(1));
        await using var sourceHarness = DocumentHoldPostgreSqlHarness.Create(source.ConnectionString, timeProvider: recoveryClock);
        var watermark = await sourceHarness.RecordWatermark(erasedBy, ct);
        var authoritative = await sourceHarness.ReadHistory(DocumentDispositionHistorySnapshot.StartFor(backupPoint), ct);
        await using var replayHarness = DocumentHoldPostgreSqlHarness.Create(replayed.ConnectionString, timeProvider: recoveryClock);
        await using var replayedSession = SubjectRequestPostgreSqlSession.Create(replayed.ConnectionString);

        // Act
        var (_, _, restoredNotes) = await replayedSession.ReadSubject(principalId, bookingId, ct);
        var replay = await replayHarness.Replay(backupPoint, authoritative, ct);
        var afterReplay = await replayedSession.ReadSubject(principalId, bookingId, ct);
        var sourceSubject = await sourceSession.ReadSubject(principalId, bookingId, ct);

        // Assert
        erased.IsSuccess.ShouldBeTrue();
        watermark.IsSuccess.ShouldBeTrue();
        restoredNotes.ShouldBe("Synthetic staff note");
        replay.IsSuccess.ShouldBeTrue();
        afterReplay.Notes.ShouldBeNull();
        afterReplay.ShouldBe(sourceSubject);
    }
}
