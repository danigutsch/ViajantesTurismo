using SharedKernel.Testing;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.CapabilityName, ViajantesTurismo.Admin.Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
[TestScope(TestScope.Integration)]
public sealed class DocumentPurgeRacePostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task A_purge_keeps_a_draft_whose_hold_commits_while_the_purge_runs()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var now = TimeProvider.System.GetUtcNow();
        var lineage = DocumentDraftInfrastructureTestData.CreateLineage(now.UtcDateTime.AddDays(-DocumentLimits.DraftRetentionDays - 1));
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await scenario.Seed(lineage);
        await using var harness = DocumentHoldPostgreSqlHarness.Create(scenario.ConnectionString);
        var commitHold = await harness.PlaceWithoutCommitting(lineage.Id, ct);

        // Act
        var purge = scenario.RunMaintenanceBatch(DocumentMaintenanceJob.Drafts, now.AddMinutes(1), ct);
        await scenario.WaitForBlockedSession(ct);
        await commitHold();
        var purged = await purge;

        // Assert
        purged.ShouldBe(0);
        var documents = await scenario.GetDocuments(ct);
        documents.ShouldHaveSingleItem().DocumentLineageId.ShouldBe(lineage.Id);
        var evidence = await scenario.GetRetentionPurgeEvidence(ct);
        evidence.ShouldHaveSingleItem().HeldCount.ShouldBe(1);
    }

    [Fact]
    public async Task A_purge_keeps_a_revision_that_commits_while_the_purge_runs()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var now = TimeProvider.System.GetUtcNow();
        var lineage = DocumentDraftInfrastructureTestData.CreateLineage(now.UtcDateTime.AddDays(-DocumentLimits.DraftRetentionDays - 1));
        var expiredId = lineage.Revisions.ShouldHaveSingleItem().Id;
        await using var scenario = await PostgreSqlDocumentStoreScenario.Create(fixture, ct);
        await scenario.Seed(lineage);
        var (revisionId, commitRevision) = await scenario.AddRevisionWithoutCommitting(expiredId, now.UtcDateTime, ct);

        // Act
        var purge = scenario.RunMaintenanceBatch(DocumentMaintenanceJob.Drafts, now, ct);
        await scenario.WaitForBlockedSession(ct);
        await commitRevision();
        var purged = await purge;

        // Assert
        purged.ShouldBe(1);
        var documents = await scenario.GetDocuments(ct);
        documents.ShouldHaveSingleItem().Id.ShouldBe(revisionId);
    }
}
