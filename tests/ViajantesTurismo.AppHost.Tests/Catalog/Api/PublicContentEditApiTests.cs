using System.Net;
using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Api;

/// <summary>Verifies through the API and PostgreSQL that two editors of one public content entry do not overwrite each other.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.Catalog)]
[TestScope(TestScope.Integration)]
public sealed class PublicContentEditApiTests(HostedTestFixture shared)
{
    [Fact]
    public async Task An_editor_who_saves_an_earlier_version_changes_nothing_until_the_entry_is_read_again()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogEditApiScenario.Start(shared, ct);
        var id = Guid.CreateVersion7();
        using var created = await scenario.SaveContent(CatalogEditApiScenario.ContentOf(id, "First"), ifMatch: null, ct);
        var (_, loaded) = await scenario.ReadContent(ct);

        // Act
        using var saved = await scenario.SaveContent(CatalogEditApiScenario.ContentOf(id, "Second"), loaded, ct);
        using var stale = await scenario.SaveContent(CatalogEditApiScenario.ContentOf(id, "Third"), loaded, ct);
        var (kept, current) = await scenario.ReadContent(ct);
        using var savedAfterRead = await scenario.SaveContent(CatalogEditApiScenario.ContentOf(id, "Third"), current, ct);
        var (stored, _) = await scenario.ReadContent(ct);

        // Assert
        created.StatusCode.ShouldBe(HttpStatusCode.OK);
        created.Headers.ETag.ShouldNotBeNull().ToString().ShouldBe(loaded);
        saved.StatusCode.ShouldBe(HttpStatusCode.OK);
        saved.Headers.ETag.ShouldNotBeNull().ToString().ShouldBe(current);
        stale.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        kept.ShouldBe("Second");
        savedAfterRead.StatusCode.ShouldBe(HttpStatusCode.OK);
        stored.ShouldBe("Third");
    }

    [Fact]
    public async Task Of_two_editors_who_save_one_version_at_the_same_moment_one_learns_that_the_entry_changed()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogEditApiScenario.Start(shared, ct);
        var id = Guid.CreateVersion7();
        using var created = await scenario.SaveContent(CatalogEditApiScenario.ContentOf(id, "First"), ifMatch: null, ct);
        var (_, loaded) = await scenario.ReadContent(ct);

        // Act
        using var edits = await scenario.EditAtOnce(
            ["PublicContent", "PublicContentVariants"],
            () => scenario.SaveContent(CatalogEditApiScenario.ContentOf(id, "Second"), loaded, ct),
            () => scenario.SaveContent(CatalogEditApiScenario.ContentOf(id, "Third"), loaded, ct),
            ct);
        var (stored, _) = await scenario.ReadContent(ct);

        // Assert
        edits.ShouldHaveOneWinner(HttpStatusCode.PreconditionFailed, "precondition_failed");
        stored.ShouldBe(edits.FirstWon ? "Second" : "Third");
    }
}
