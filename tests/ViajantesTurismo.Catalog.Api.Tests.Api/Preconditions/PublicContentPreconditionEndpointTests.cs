using System.Text.Json;
using SharedKernel.HttpCaching.AspNetCore;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Preconditions;

/// <summary>Covers the entity tag of a public content entry, and the <c>If-Match</c> that guards a change of it.</summary>
[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.Catalog)]
public sealed class PublicContentPreconditionEndpointTests
{
    private static readonly Uri Route = new("/api/v1/catalog/public-content/home.hero", UriKind.Relative);

    [Fact]
    public async Task The_entity_tag_of_a_read_guards_the_change_of_a_stored_entry()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var factory = CatalogApiTestHost.Create();
        using var client = factory.CreateClient();
        var original = CatalogApiCachingTestData.CreateContentRequest("Original");

        // Act
        using var created = await client.PutIfMatch(Route, original, ifMatch: null, ct);
        using var read = await client.GetAsync(Route, ct);
        using var changed = await client.PutIfMatch(
            Route, CatalogApiCachingTestData.CreateContentRequest("Changed", original.Id), read.Headers.ETag?.ToString(), ct);

        // Assert
        created.StatusCode.ShouldBe(HttpStatusCode.OK);
        created.Headers.ETag.ShouldNotBeNull().Tag.ShouldBe("\"1\"");
        var entityTag = read.Headers.ETag.ShouldNotBeNull();
        entityTag.IsWeak.ShouldBeFalse();
        entityTag.Tag.ShouldBe("\"1\"");
        changed.StatusCode.ShouldBe(HttpStatusCode.OK);
        changed.Headers.ETag.ShouldNotBeNull().Tag.ShouldBe("\"2\"");
    }

    [Theory]
    [InlineData("home.hero", null, HttpStatusCode.PreconditionRequired, PreconditionProblems.RequiredCode)]
    [InlineData("home.hero", "1", HttpStatusCode.BadRequest, PreconditionProblems.InvalidIfMatchCode)]
    [InlineData("home.hero", "\"2\"", HttpStatusCode.PreconditionFailed, PreconditionProblems.FailedCode)]
    [InlineData("home.hero", "W/\"1\"", HttpStatusCode.PreconditionFailed, PreconditionProblems.FailedCode)]
    [InlineData("home.footer", "\"1\"", HttpStatusCode.PreconditionFailed, PreconditionProblems.FailedCode)]
    public async Task A_change_that_does_not_name_the_stored_version_changes_nothing(
        string key, string? ifMatch, HttpStatusCode expectedStatus, string expectedCode)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var factory = CatalogApiTestHost.Create();
        using var client = factory.CreateClient();
        var original = CatalogApiCachingTestData.CreateContentRequest("Original");
        using var created = await client.PutIfMatch(Route, original, ifMatch: null, ct);

        // Act
        using var change = await client.PutIfMatch(
            new Uri($"/api/v1/catalog/public-content/{key}", UriKind.Relative),
            CatalogApiCachingTestData.CreateContentRequest("Changed", original.Id),
            ifMatch,
            ct);
        var problem = await change.Content.ReadFromJsonAsync<JsonElement>(ct);
        var stored = await client.GetFromJsonAsync<PublicContentDto>(Route, ct);
        var overview = await client.GetFromJsonAsync<PublicContentOverviewPageDto>(new Uri("/api/v1/catalog/public-content-overview", UriKind.Relative), ct);

        // Assert
        change.StatusCode.ShouldBe(expectedStatus);
        problem.GetProperty(ApiProblemCodes.ExtensionName).GetString().ShouldBe(expectedCode);
        stored.ShouldNotBeNull().Variants.Select(variant => variant.Title).ShouldContain("Original");
        overview.ShouldNotBeNull().Total.ShouldBe(1);
    }

    [Fact]
    public async Task A_key_that_another_entry_uses_stays_a_conflict_when_the_save_names_a_version()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var factory = CatalogApiTestHost.Create();
        using var client = factory.CreateClient();
        using var created = await client.PutIfMatch(Route, CatalogApiCachingTestData.CreateContentRequest("Original"), ifMatch: null, ct);

        // Act
        using var conflict = await client.PutIfMatch(Route, CatalogApiCachingTestData.CreateContentRequest("Other"), "\"1\"", ct);
        var problem = await conflict.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        problem.GetProperty(ApiProblemCodes.ExtensionName).GetString().ShouldBe(ApiProblemCodes.ContentKeyInUse);
    }
}
