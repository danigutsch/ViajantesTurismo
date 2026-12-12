using System.Net;
using Microsoft.AspNetCore.OutputCaching;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Endpoints;

/// <summary>Verifies blank-key rejection, the overview page and cache invalidation failures of the public content routes.</summary>
public sealed class CatalogPublicContentEndpointTests
{
    private const string ManagementPath = "/api/v1/catalog/public-content";

    [Theory]
    [InlineData("/api/v1/public/catalog/content/%20")]
    [InlineData(ManagementPath + "/%20")]
    public async Task Reading_public_content_rejects_a_blank_key(string path)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Saving_public_content_rejects_a_blank_key_and_saves_nothing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PutAsJsonAsync(
            new Uri(ManagementPath + "/%20", UriKind.Relative), PublicContentEndpointTestData.CreateWelcomeRequest(), ct);
        var saved = await scenario.PublicContent.ListOverviewPage(null, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        saved.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task Overview_page_lists_saved_content_with_its_publication_state()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();
        using var saved = await client.PutAsJsonAsync(
            new Uri(ManagementPath + "/home.hero", UriKind.Relative), PublicContentEndpointTestData.CreateWelcomeRequest(), ct);

        // Act
        var overview = await client.GetFromJsonAsync<PublicContentOverviewPageDto>(
            new Uri("/api/v1/catalog/public-content-overview", UriKind.Relative), ct);

        // Assert
        saved.StatusCode.ShouldBe(HttpStatusCode.OK);
        overview.ShouldNotBeNull().Total.ShouldBe(1);
        overview.Items.ShouldHaveSingleItem().ShouldBe(new PublicContentOverviewItemDto("HOME.HERO", "Published"));
    }

    [Fact]
    public async Task Saving_public_content_succeeds_when_the_public_cache_cannot_be_invalidated()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var cache = new FailingEvictionOutputCacheStore();
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        scenario.Replace<IOutputCacheStore>(cache);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PutAsJsonAsync(
            new Uri(ManagementPath + "/home.hero", UriKind.Relative), PublicContentEndpointTestData.CreateWelcomeRequest(), ct);
        var content = await response.Content.ReadFromJsonAsync<PublicContentDto>(ct);
        var saved = await scenario.PublicContent.GetContent("HOME.HERO", ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        content.ShouldNotBeNull().Key.ShouldBe("HOME.HERO");
        cache.EvictionAttempts.ShouldBe(1);
        saved.ShouldNotBeNull().Key.ShouldBe("HOME.HERO");
    }
}
