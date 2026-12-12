using System.Net;
using System.Text.Json;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.UnitTests.Endpoints;

/// <summary>Verifies which variant the public content routes serve, and when they hide or reject content.</summary>
public sealed class CatalogPublicContentReadEndpointTests
{
    private const string ManagementPath = "/api/v1/catalog/public-content";
    private const string PublicPath = "/api/v1/public/catalog/content";

    [Theory]
    [InlineData("", "Welcome")]
    [InlineData("?culture=pt-BR", "Bem-vindo")]
    [InlineData("?language=pt-BR", "Bem-vindo")]
    [InlineData("?language=%20&culture=pt-BR", "Bem-vindo")]
    public async Task Published_content_is_served_in_the_requested_language_and_may_be_cached(string query, string expectedTitle)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();
        using var saved = await client.PutAsJsonAsync(
            new Uri(ManagementPath + "/home.hero", UriKind.Relative), PublicContentEndpointTestData.CreateWelcomeRequest(), ct);

        // Act
        using var response = await client.GetAsync(new Uri($"{PublicPath}/home.hero{query}", UriKind.Relative), ct);
        var variant = await response.Content.ReadFromJsonAsync<PublicContentVariantDto>(ct);

        // Assert
        saved.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        variant.ShouldNotBeNull().Title.ShouldBe(expectedTitle);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeFalse();
    }

    [Fact]
    public async Task Public_content_rejects_an_unsupported_language_without_caching()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();
        using var saved = await client.PutAsJsonAsync(
            new Uri(ManagementPath + "/home.hero", UriKind.Relative), PublicContentEndpointTestData.CreateWelcomeRequest(), ct);

        // Act
        using var response = await client.GetAsync(new Uri($"{PublicPath}/home.hero?language=not-a-language-tag", UriKind.Relative), ct);

        // Assert
        saved.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Public_content_hides_unknown_keys_and_content_still_in_review(bool savedInReview)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();
        if (savedInReview)
        {
            using var saved = await client.PutAsJsonAsync(
                new Uri(ManagementPath + "/home.hero", UriKind.Relative), PublicContentEndpointTestData.CreateWelcomeRequestInReview(), ct);
            saved.EnsureSuccessStatusCode();
        }

        // Act
        using var response = await client.GetAsync(new Uri(PublicPath + "/home.hero", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
    }

    [Fact]
    public async Task Management_read_returns_every_variant_in_supported_language_order()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();
        using var saved = await client.PutAsJsonAsync(
            new Uri(ManagementPath + "/home.hero", UriKind.Relative), PublicContentEndpointTestData.CreatePortugueseFirstWelcomeRequest(), ct);

        // Act
        using var response = await client.GetAsync(new Uri(ManagementPath + "/home.hero", UriKind.Relative), ct);
        var content = await response.Content.ReadFromJsonAsync<PublicContentDto>(ct);

        // Assert
        saved.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        content.ShouldNotBeNull().Key.ShouldBe("HOME.HERO");
        content.PublicationState.ShouldBe("Published");
        content.Variants.Select(variant => variant.Language).ToArray().ShouldBe(
            [PublicContentLanguageTags.EnglishUnitedStates, PublicContentLanguageTags.PortugueseBrazil]);
    }

    [Fact]
    public async Task Management_read_of_an_unknown_key_is_not_found()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri(ManagementPath + "/home.hero", UriKind.Relative), ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Saving_content_without_every_supported_language_is_a_validation_problem_and_saves_nothing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.PutAsJsonAsync(
            new Uri(ManagementPath + "/home.hero", UriKind.Relative), PublicContentEndpointTestData.CreateEnglishOnlyWelcomeRequest(), ct);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        var saved = await scenario.PublicContent.ListOverviewPage(null, ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        problem.GetProperty("errors").GetProperty("Variants").GetArrayLength().ShouldBe(1);
        saved.Items.ShouldBeEmpty();
    }
}
