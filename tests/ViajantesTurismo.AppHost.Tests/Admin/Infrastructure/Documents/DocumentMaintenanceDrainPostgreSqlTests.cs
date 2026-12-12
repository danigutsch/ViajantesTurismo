using Microsoft.Extensions.DependencyInjection;
using SharedKernel.DispositionHold;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, ViajantesTurismo.Admin.Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class DocumentMaintenanceDrainPostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task The_draft_drain_keeps_an_expired_draft_under_hold_and_records_it_as_held()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var now = TimeProvider.System.GetUtcNow();
        var lineage = DocumentDraftInfrastructureTestData.CreateLineage(now.UtcDateTime.AddDays(-DocumentLimits.DraftRetentionDays - 1));
        var documentId = lineage.Revisions.ShouldHaveSingleItem().Id;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await scenario.Seed(lineage);
        await using var harness = DocumentHoldPostgreSqlHarness.Create(scenario.ConnectionString, timeProvider: new FakeTimeProvider(now));
        _ = await harness.Place(documentId, ct);

        // Act
        var purged = await scenario.RunMaintenanceBatch(DocumentMaintenanceJob.Drafts, now, ct);

        // Assert
        purged.ShouldBe(0);
        var documents = await scenario.GetDocuments(ct);
        documents.ShouldHaveSingleItem().Id.ShouldBe(documentId);
        var history = await scenario.ReadMaintenanceHistory(ct);
        var run = history.DraftRuns.ShouldHaveSingleItem();
        run.PurgedCount.ShouldBe(0);
        run.HeldCount.ShouldBe(1);
    }

    [Fact]
    public async Task A_refused_draft_purge_deletes_nothing_and_persists_refused_evidence()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var now = TimeProvider.System.GetUtcNow();
        var lineage = DocumentDraftInfrastructureTestData.CreateLineage(now.UtcDateTime.AddDays(-DocumentLimits.DraftRetentionDays - 1));
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await scenario.Seed(lineage);
        var guard = new FakeDispositionHoldGuard { Failure = new DispositionHoldStateUnknownException() };

        // Act
        Func<Task> purge = () => scenario.RunMaintenanceBatch(
            DocumentMaintenanceJob.Drafts, now, ct, services => services.AddSingleton<IDispositionHoldGuard>(guard));

        // Assert
        await purge.ShouldThrow<DispositionHoldStateUnknownException>();
        var allEvidence = await scenario.GetRetentionPurgeEvidence(ct);
        var evidence = allEvidence.ShouldHaveSingleItem();
        evidence.Kind.ShouldBe(DocumentRetentionPurgeKind.Drafts);
        evidence.Outcome.ShouldBe(DocumentRetentionPurgeOutcome.Refused);
        evidence.PurgedCount.ShouldBe(0);
        evidence.HeldCount.ShouldBe(0);
        var remaining = await scenario.GetDocuments(ct);
        remaining.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task A_refused_idempotency_purge_deletes_nothing_and_persists_refused_evidence()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var now = TimeProvider.System.GetUtcNow();
        var lineage = DocumentDraftInfrastructureTestData.CreateLineage(now.UtcDateTime);
        var documentId = lineage.Revisions.ShouldHaveSingleItem().Id;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await scenario.Seed(lineage);
        await scenario.SeedIdempotencyEntry(
            $"admin.documents.regenerate-draft:{documentId:N}", "free-1", now.AddDays(-40), now.AddDays(-39), lineage.Id.ToString("N"), ct);
        var guard = new FakeDispositionHoldGuard { Failure = new DispositionHoldStateUnknownException() };

        // Act
        Func<Task> purge = () => scenario.RunMaintenanceBatch(
            DocumentMaintenanceJob.Idempotency, now, ct, services => services.AddSingleton<IDispositionHoldGuard>(guard));

        // Assert
        await purge.ShouldThrow<DispositionHoldStateUnknownException>();
        var allEvidence = await scenario.GetRetentionPurgeEvidence(ct);
        var evidence = allEvidence.ShouldHaveSingleItem();
        evidence.Kind.ShouldBe(DocumentRetentionPurgeKind.IdempotencyEntries);
        evidence.Outcome.ShouldBe(DocumentRetentionPurgeOutcome.Refused);
        evidence.PurgedCount.ShouldBe(0);
        evidence.HeldCount.ShouldBe(0);
        var remaining = await scenario.GetIdempotencyKeys(ct);
        remaining.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task A_refused_audit_purge_deletes_nothing_and_persists_refused_evidence()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var now = TimeProvider.System.GetUtcNow();
        var lineage = DocumentDraftInfrastructureTestData.CreateLineage(now.UtcDateTime);
        var expired = DocumentAuditInfrastructureTestData.CreateRecord(
            now.UtcDateTime.AddMonths(-25), lineage.Revisions.ShouldHaveSingleItem().Id);
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await scenario.Seed(lineage);
        await scenario.SeedAudit(expired);
        var guard = new FakeDispositionHoldGuard { Failure = new DispositionHoldStateUnknownException() };

        // Act
        Func<Task> purge = () => scenario.RunMaintenanceBatch(
            DocumentMaintenanceJob.Audit, now, ct, services => services.AddSingleton<IDispositionHoldGuard>(guard));

        // Assert
        await purge.ShouldThrow<DispositionHoldStateUnknownException>();
        var allEvidence = await scenario.GetPurgeEvidence(ct);
        var evidence = allEvidence.ShouldHaveSingleItem();
        evidence.Outcome.ShouldBe(DocumentAuditOutcome.Refused);
        evidence.PurgedCount.ShouldBe(0);
        var kept = await scenario.GetAuditRecord(expired.Id, ct);
        kept.ShouldNotBeNull();
    }

    [Fact]
    public async Task A_job_outside_the_allowlist_is_refused_by_the_drain_and_records_no_run()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var now = TimeProvider.System.GetUtcNow();
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await scenario.MigrateTo(null, ct);

        // Act
        Func<Task> run = () => scenario.RunMaintenanceBatch((DocumentMaintenanceJob)999, now, ct);

        // Assert
        _ = await run.ShouldThrow<ArgumentOutOfRangeException>();
        var history = await scenario.ReadMaintenanceHistory(ct);
        history.DraftRuns.ShouldBeEmpty();
        history.AuditRuns.ShouldBeEmpty();
        history.IdempotencyRuns.ShouldBeEmpty();
    }

    [Fact]
    public async Task The_holds_of_a_document_are_listed_in_placement_order_and_an_unknown_document_is_not_found()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var clock = new FakeTimeProvider(TimeProvider.System.GetUtcNow());
        var lineage = DocumentDraftInfrastructureTestData.CreateLineage(clock.GetUtcNow().UtcDateTime);
        var other = DocumentDraftInfrastructureTestData.CreateLineage(clock.GetUtcNow().UtcDateTime);
        var documentId = lineage.Revisions.ShouldHaveSingleItem().Id;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await scenario.Seed(lineage, other);
        await using var harness = DocumentHoldPostgreSqlHarness.Create(scenario.ConnectionString, timeProvider: clock);
        var first = await harness.Place(documentId, ct);
        clock.CurrentInstant = clock.CurrentInstant.AddMinutes(1);
        var second = await harness.Place(documentId, ct);
        _ = await harness.Place(other.Revisions.ShouldHaveSingleItem().Id, ct);

        // Act
        var listed = await harness.List(documentId, ct);
        var unknown = await harness.List(Guid.CreateVersion7(), ct);

        // Assert
        listed.IsSuccess.ShouldBeTrue(listed.ErrorDetails?.Detail);
        listed.Value.Select(hold => hold.Id).ShouldBe([first, second]);
        unknown.Status.ShouldBe(ResultStatus.NotFound);
    }
}
