using System.Net;
using System.Text.Json;
using SharedKernel.Npgsql.Testing;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Api;

/// <summary>Verifies through the API and PostgreSQL that two administrators of one photo credit do not overwrite each other.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.Catalog)]
[TestScope(TestScope.Integration)]
public sealed class PhotoCreditEditApiTests(HostedTestFixture shared)
{
    [Fact]
    public async Task An_approval_of_an_earlier_version_does_not_approve_the_text_that_replaced_it()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogEditApiScenario.Start(database.ConnectionString, ct);
        var imageId = await scenario.SeedPendingImage(ct);
        using var recorded = await scenario.RecordCredit(imageId, "Ana Silva", ifMatch: null, ct);
        var (_, loaded) = await scenario.ReadCredit(imageId, ct);

        // Act
        using var revised = await scenario.RecordCredit(imageId, "Bruno Costa", loaded, ct);
        using var stale = await scenario.ChangeCredit(imageId, "approve", loaded, ct);
        var (kept, current) = await scenario.ReadCredit(imageId, ct);
        using var approvedAfterRead = await scenario.ChangeCredit(imageId, "approve", current, ct);
        var (stored, _) = await scenario.ReadCredit(imageId, ct);

        // Assert
        recorded.StatusCode.ShouldBe(HttpStatusCode.OK);
        recorded.Headers.ETag.ShouldNotBeNull().ToString().ShouldBe(loaded);
        revised.StatusCode.ShouldBe(HttpStatusCode.OK);
        revised.Headers.ETag.ShouldNotBeNull().ToString().ShouldBe(current);
        stale.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        kept.Credit.CreatorName.ShouldBe("Bruno Costa");
        kept.Status.ShouldBe(CatalogPhotoCreditStatus.Recorded);
        kept.Audit.Count.ShouldBe(2);
        approvedAfterRead.StatusCode.ShouldBe(HttpStatusCode.OK);
        stored.Status.ShouldBe(CatalogPhotoCreditStatus.Approved);
    }

    [Fact]
    public async Task Of_two_administrators_who_revise_one_version_at_the_same_moment_one_learns_that_the_credit_changed()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogEditApiScenario.Start(database.ConnectionString, ct);
        var imageId = await scenario.SeedPendingImage(ct);
        using var recorded = await scenario.RecordCredit(imageId, "Ana Silva", ifMatch: null, ct);
        var (_, loaded) = await scenario.ReadCredit(imageId, ct);
        await using var writes = await TableInsertLock.Take(database.DataSource, ["PhotoCredits", "PhotoCreditAuditRecords"], ct);

        // Act
        var firstSave = scenario.RecordCredit(imageId, "Bruno Costa", loaded, ct);
        var secondSave = scenario.RecordCredit(imageId, "Carla Dias", loaded, ct);
        await writes.WaitForWaiters(2, ct);
        await writes.Commit(ct);
        using var first = await firstSave;
        using var second = await secondSave;
        var (won, lost) = first.IsSuccessStatusCode ? (first, second) : (second, first);
        var problem = await lost.Content.ReadFromJsonAsync<JsonElement>(ct);
        var (stored, _) = await scenario.ReadCredit(imageId, ct);

        // Assert
        won.StatusCode.ShouldBe(HttpStatusCode.OK);
        lost.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        problem.GetProperty("code").GetString().ShouldBe("precondition_failed");
        stored.Credit.CreatorName.ShouldBe(first.IsSuccessStatusCode ? "Bruno Costa" : "Carla Dias");
        stored.Audit.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Of_two_administrators_who_record_the_first_credit_at_the_same_moment_one_learns_that_it_is_recorded()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogEditApiScenario.Start(database.ConnectionString, ct);
        var imageId = await scenario.SeedPendingImage(ct);
        await using var writes = await TableInsertLock.Take(database.DataSource, ["PhotoCredits", "PhotoCreditAuditRecords"], ct);

        // Act
        var firstSave = scenario.RecordCredit(imageId, "Ana Silva", ifMatch: null, ct);
        var secondSave = scenario.RecordCredit(imageId, "Bruno Costa", ifMatch: null, ct);
        await writes.WaitForWaiters(2, ct);
        await writes.Commit(ct);
        using var first = await firstSave;
        using var second = await secondSave;
        var (won, lost) = first.IsSuccessStatusCode ? (first, second) : (second, first);
        var problem = await lost.Content.ReadFromJsonAsync<JsonElement>(ct);
        var (stored, _) = await scenario.ReadCredit(imageId, ct);

        // Assert
        won.StatusCode.ShouldBe(HttpStatusCode.OK);
        lost.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        problem.GetProperty("code").GetString().ShouldBe("concurrency_conflict");
        stored.Credit.CreatorName.ShouldBe(first.IsSuccessStatusCode ? "Ana Silva" : "Bruno Costa");
        stored.Audit.ShouldHaveSingleItem();
    }
}
