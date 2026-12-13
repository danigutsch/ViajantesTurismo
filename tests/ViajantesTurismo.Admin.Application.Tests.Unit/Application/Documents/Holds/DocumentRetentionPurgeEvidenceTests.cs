using SharedKernel.DispositionHold;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents.Holds;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentRetentionPurgeEvidenceTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 31, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Draft_purge_records_succeeded_evidence_with_the_held_count_in_one_save()
    {
        // Arrange
        var expired = DocumentDraftTestData.Create(Now.UtcDateTime.AddDays(-DocumentLimits.DraftRetentionDays));
        var store = new FakeDocumentStore();
        store.Documents.Add(expired.Id, expired);
        var holds = new InMemoryDispositionHoldStore();
        var hold = Hold.Place(Guid.CreateVersion7(), DocumentHoldScopes.ForLineage(expired.DocumentLineageId), HoldBasis.Investigation, "purpose.review", "authority:case", "actor-1", Now, Now, Now.AddDays(30));
        holds.Holds.Add(hold);
        var guard = new FakeDispositionHoldGuard();
        guard.RestrainingHoldIds.Add(hold.Id);
        var evidence = new FakeDocumentPurgeEvidenceStore();
        var unitOfWork = new FakeUnitOfWork();
        var clock = new FakeTimeProvider(Now);
        var handler = new PurgeExpiredDraftsCommandHandler(store, evidence, unitOfWork, new DocumentHoldGate(guard, holds, clock), clock);

        // Act
        var counts = await handler.Handle(new PurgeExpiredDraftsCommand(), TestContext.Current.CancellationToken);

        // Assert
        counts.Value.ShouldBe(new DocumentPurgeCounts(0, 1));
        var record = evidence.Records.ShouldHaveSingleItem();
        record.Kind.ShouldBe(DocumentRetentionPurgeKind.Drafts);
        record.Outcome.ShouldBe(DocumentRetentionPurgeOutcome.Succeeded);
        record.PurgedCount.ShouldBe(0);
        record.HeldCount.ShouldBe(1);
        record.OccurredAtUtc.ShouldBe(Now.UtcDateTime);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Draft_purge_records_succeeded_evidence_with_zero_held_when_no_hold_applies()
    {
        // Arrange
        var expired = DocumentDraftTestData.Create(Now.UtcDateTime.AddDays(-DocumentLimits.DraftRetentionDays));
        var store = new FakeDocumentStore();
        store.Documents.Add(expired.Id, expired);
        var evidence = new FakeDocumentPurgeEvidenceStore();
        var clock = new FakeTimeProvider(Now);
        var handler = new PurgeExpiredDraftsCommandHandler(store, evidence, new FakeUnitOfWork(), new DocumentHoldGate(new FakeDispositionHoldGuard(), new InMemoryDispositionHoldStore(), clock), clock);

        // Act
        var counts = await handler.Handle(new PurgeExpiredDraftsCommand(), TestContext.Current.CancellationToken);

        // Assert
        counts.Value.ShouldBe(new DocumentPurgeCounts(1, 0));
        var record = evidence.Records.ShouldHaveSingleItem();
        record.Outcome.ShouldBe(DocumentRetentionPurgeOutcome.Succeeded);
        record.PurgedCount.ShouldBe(1);
        record.HeldCount.ShouldBe(0);
    }

    [Fact]
    public async Task Draft_purge_removes_nothing_and_claims_no_success_when_hold_state_is_unknown()
    {
        // Arrange
        var expired = DocumentDraftTestData.Create(Now.UtcDateTime.AddDays(-DocumentLimits.DraftRetentionDays));
        var store = new FakeDocumentStore();
        store.Documents.Add(expired.Id, expired);
        var unknown = new DispositionHoldStateUnknownException();
        var guard = new FakeDispositionHoldGuard { Failure = unknown };
        var evidence = new FakeDocumentPurgeEvidenceStore();
        var clock = new FakeTimeProvider(Now);
        var handler = new PurgeExpiredDraftsCommandHandler(store, evidence, new FakeUnitOfWork(), new DocumentHoldGate(guard, new InMemoryDispositionHoldStore(), clock), clock);

        // Act
        Func<Task> purge = () => handler.Handle(new PurgeExpiredDraftsCommand(), TestContext.Current.CancellationToken).AsTask();
        var thrown = await purge.ShouldThrow<DispositionHoldStateUnknownException>();

        // Assert
        thrown.ShouldBeSameAs(unknown);
        store.Documents.ContainsKey(expired.Id).ShouldBeTrue();
        evidence.Records.ShouldBeEmpty();
    }

    [Fact]
    public async Task Idempotency_purge_records_succeeded_evidence_with_the_held_count()
    {
        // Arrange
        var lineageId = Guid.CreateVersion7();
        var holds = new InMemoryDispositionHoldStore();
        var hold = Hold.Place(Guid.CreateVersion7(), DocumentHoldScopes.ForLineage(lineageId), HoldBasis.LegalClaim, "purpose.claim", "authority:case", "actor-1", Now, Now, Now.AddDays(30));
        holds.Holds.Add(hold);
        var guard = new FakeDispositionHoldGuard();
        guard.RestrainingHoldIds.Add(hold.Id);
        var retention = new FakeDocumentIdempotencyRetentionStore { PurgedCount = 3 };
        retention.CandidateLineageIds.Add(lineageId);
        var evidence = new FakeDocumentPurgeEvidenceStore();
        var clock = new FakeTimeProvider(Now);
        var handler = new PurgeExpiredDocumentIdempotencyEntriesCommandHandler(retention, evidence, new FakeUnitOfWork(), new DocumentHoldGate(guard, holds, clock), clock);

        // Act
        var counts = await handler.Handle(new PurgeExpiredDocumentIdempotencyEntriesCommand(), TestContext.Current.CancellationToken);

        // Assert
        counts.Value.ShouldBe(new DocumentPurgeCounts(3, 1));
        var record = evidence.Records.ShouldHaveSingleItem();
        record.Kind.ShouldBe(DocumentRetentionPurgeKind.IdempotencyEntries);
        record.Outcome.ShouldBe(DocumentRetentionPurgeOutcome.Succeeded);
        record.PurgedCount.ShouldBe(3);
        record.HeldCount.ShouldBe(1);
    }

    [Fact]
    public async Task Idempotency_purge_records_succeeded_evidence_with_zero_held_when_no_hold_applies()
    {
        // Arrange
        var retention = new FakeDocumentIdempotencyRetentionStore { PurgedCount = 2 };
        var evidence = new FakeDocumentPurgeEvidenceStore();
        var clock = new FakeTimeProvider(Now);
        var handler = new PurgeExpiredDocumentIdempotencyEntriesCommandHandler(retention, evidence, new FakeUnitOfWork(), new DocumentHoldGate(new FakeDispositionHoldGuard(), new InMemoryDispositionHoldStore(), clock), clock);

        // Act
        var counts = await handler.Handle(new PurgeExpiredDocumentIdempotencyEntriesCommand(), TestContext.Current.CancellationToken);

        // Assert
        counts.Value.ShouldBe(new DocumentPurgeCounts(2, 0));
        var record = evidence.Records.ShouldHaveSingleItem();
        record.PurgedCount.ShouldBe(2);
        record.HeldCount.ShouldBe(0);
    }

    [Fact]
    public async Task Idempotency_purge_claims_no_success_when_hold_state_is_unknown()
    {
        // Arrange
        var unknown = new DispositionHoldStateUnknownException();
        var guard = new FakeDispositionHoldGuard { Failure = unknown };
        var retention = new FakeDocumentIdempotencyRetentionStore { PurgedCount = 4 };
        retention.CandidateLineageIds.Add(Guid.CreateVersion7());
        var evidence = new FakeDocumentPurgeEvidenceStore();
        var clock = new FakeTimeProvider(Now);
        var handler = new PurgeExpiredDocumentIdempotencyEntriesCommandHandler(retention, evidence, new FakeUnitOfWork(), new DocumentHoldGate(guard, new InMemoryDispositionHoldStore(), clock), clock);

        // Act
        Func<Task> purge = () => handler.Handle(new PurgeExpiredDocumentIdempotencyEntriesCommand(), TestContext.Current.CancellationToken).AsTask();
        var thrown = await purge.ShouldThrow<DispositionHoldStateUnknownException>();

        // Assert
        thrown.ShouldBeSameAs(unknown);
        evidence.Records.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(DocumentRetentionPurgeKind.Drafts)]
    [InlineData(DocumentRetentionPurgeKind.IdempotencyEntries)]
    public async Task Refused_purge_is_stored_as_evidence_without_counts(DocumentRetentionPurgeKind kind)
    {
        // Arrange
        var evidence = new FakeDocumentPurgeEvidenceStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new RecordRefusedDocumentPurgeCommandHandler(evidence, unitOfWork, new FakeTimeProvider(Now));

        // Act
        var result = await handler.Handle(new RecordRefusedDocumentPurgeCommand(kind), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var record = evidence.Records.ShouldHaveSingleItem();
        record.Kind.ShouldBe(kind);
        record.Outcome.ShouldBe(DocumentRetentionPurgeOutcome.Refused);
        record.PurgedCount.ShouldBe(0);
        record.HeldCount.ShouldBe(0);
        record.OccurredAtUtc.ShouldBe(Now.UtcDateTime);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Refused_purge_of_an_unknown_kind_is_rejected_and_stores_nothing()
    {
        // Arrange
        var evidence = new FakeDocumentPurgeEvidenceStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new RecordRefusedDocumentPurgeCommandHandler(evidence, unitOfWork, new FakeTimeProvider(Now));

        // Act
        var result = await handler.Handle(new RecordRefusedDocumentPurgeCommand((DocumentRetentionPurgeKind)999), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        evidence.Records.ShouldBeEmpty();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}
