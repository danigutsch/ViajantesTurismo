using System.Net;
using System.Text.Json;
using SharedKernel.Npgsql.Testing;
using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Api;

/// <summary>Verifies through the API and PostgreSQL that two reviewers of one photo do not overwrite each other.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.Catalog)]
[TestScope(TestScope.Integration)]
public sealed class ImageReviewEditApiTests(HostedTestFixture shared)
{
    [Fact]
    public async Task A_reviewer_who_approves_an_earlier_version_changes_nothing_until_the_photo_is_read_again()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogEditApiScenario.Start(database.ConnectionString, ct);
        var imageId = await scenario.SeedPendingImage(ct);
        var (_, loaded) = await scenario.ReadImage(imageId, ct);

        // Act
        using var approved = await scenario.Review(imageId, "Riders at dawn", loaded, ct);
        using var stale = await scenario.Review(imageId, "Riders at dusk", loaded, ct);
        var (kept, current) = await scenario.ReadImage(imageId, ct);
        using var approvedAfterRead = await scenario.Review(imageId, "Riders at dusk", current, ct);
        var (stored, _) = await scenario.ReadImage(imageId, ct);

        // Assert
        approved.StatusCode.ShouldBe(HttpStatusCode.OK);
        approved.Headers.ETag.ShouldNotBeNull().ToString().ShouldBe(current);
        stale.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        kept.ShouldBe("Riders at dawn");
        approvedAfterRead.StatusCode.ShouldBe(HttpStatusCode.OK);
        stored.ShouldBe("Riders at dusk");
    }

    [Fact]
    public async Task Of_two_reviewers_who_approve_one_version_at_the_same_moment_one_learns_that_the_photo_changed()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogEditApiScenario.Start(database.ConnectionString, ct);
        var imageId = await scenario.SeedPendingImage(ct);
        var (_, loaded) = await scenario.ReadImage(imageId, ct);
        await using var writes = await TableInsertLock.Take(database.DataSource, ["PublicMediaImages"], ct);

        // Act
        var firstReview = scenario.Review(imageId, "Riders at dawn", loaded, ct);
        var secondReview = scenario.Review(imageId, "Riders at dusk", loaded, ct);
        await writes.WaitForWaiters(2, ct);
        await writes.Commit(ct);
        using var first = await firstReview;
        using var second = await secondReview;
        var (won, lost) = first.IsSuccessStatusCode ? (first, second) : (second, first);
        var problem = await lost.Content.ReadFromJsonAsync<JsonElement>(ct);
        var (stored, _) = await scenario.ReadImage(imageId, ct);

        // Assert
        won.StatusCode.ShouldBe(HttpStatusCode.OK);
        lost.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        problem.GetProperty("code").GetString().ShouldBe("precondition_failed");
        stored.ShouldBe(first.IsSuccessStatusCode ? "Riders at dawn" : "Riders at dusk");
    }
}
