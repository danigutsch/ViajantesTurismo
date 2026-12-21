namespace ViajantesTurismo.Public.Web.Tests.Hosting;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class PublicWebCachingTests
{
    [Theory]
    [InlineData("/en/")]
    [InlineData("/pt/group-bike-tours")]
    [InlineData("/en/group-bike-tours/camino-norte")]
    [InlineData("/pt/gallery")]
    [InlineData("/sitemap.xml")]
    public async Task Tour_dependent_content_is_not_stored(string path)
    {
        // Arrange
        var catalogApi = new FakePublicCatalogApiClient();
        catalogApi.AddTour(PublicTourTestData.CreateDetails("camino-norte", "Camino Norte"));
        await using var site = PublicSite.Start(catalogApi);

        // Act
        using var response = await site.Get(path);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.ShouldNotBeStored();
    }

    [Fact]
    public async Task Unversioned_theme_stylesheet_retains_public_cache_metadata()
    {
        // Arrange
        var catalogApi = new FakePublicCatalogApiClient();
        catalogApi.AddTour(PublicTourTestData.CreateDetails("camino-norte", "Camino Norte"));
        await using var site = PublicSite.Start(catalogApi);

        // Act
        using var response = await site.Get("/theme.css");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var cacheControl = response.Headers.CacheControl.ShouldNotBeNull();
        cacheControl.Public.ShouldBeTrue();
        cacheControl.MaxAge.ShouldBe(TimeSpan.FromSeconds(60));
        cacheControl.ToString().ShouldNotContain("stale-while-revalidate", StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Culture_redirect_is_not_publicly_cacheable()
    {
        // Arrange
        await using var site = PublicSite.Start();
        site.WithoutFollowingRedirects();

        // Act
        using var response = await site.Get("/gallery");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var isPublic = response.Headers.CacheControl?.Public ?? false;
        isPublic.ShouldBeFalse();
        response.Headers.Vary.ShouldContain("Accept-Language");
    }

    [Fact]
    public async Task Public_tour_list_reflects_catalog_updates()
    {
        // Arrange
        var catalogApi = new FakePublicCatalogApiClient();
        catalogApi.AddTour(PublicTourTestData.CreateDetails("camino-norte", "Camino Norte"));
        await using var site = PublicSite.Start(catalogApi);

        // Act
        using var firstResponse = await site.Get("/en/group-bike-tours");
        catalogApi.AddTour(PublicTourTestData.CreateDetails("atlantic-way", "Atlantic Way"));
        using var updatedResponse = await site.Get("/en/group-bike-tours");

        // Assert
        firstResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        firstResponse.Text.ShouldContain("Camino Norte", StringComparison.Ordinal);
        updatedResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        updatedResponse.Text.ShouldContain("Camino Norte", StringComparison.Ordinal);
        updatedResponse.Text.ShouldContain("Atlantic Way", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Public_ssr_load_failures_are_not_cacheable()
    {
        // Arrange
        var catalogApi = new FakePublicCatalogApiClient { FailListRequests = true };
        await using var site = PublicSite.Start(catalogApi);

        // Act
        using var response = await site.Get("/en/group-bike-tours");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        response.ShouldForbidEveryCache();
        response.Text.ShouldContain("Tours could not be loaded right now.", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sitemap_XML_failure_is_not_cacheable()
    {
        // Arrange
        var catalogApi = new FakePublicCatalogApiClient { FailListRequests = true };
        await using var site = PublicSite.Start(catalogApi);

        // Act
        using var response = await site.Get("/sitemap.xml");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        response.ShouldForbidEveryCache();
    }

    [Fact]
    public async Task Error_endpoint_is_not_cacheable()
    {
        // Arrange
        await using var site = PublicSite.Start();
        site.WithoutFollowingRedirects();

        // Act
        using var response = await site.Get("/Error");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        response.ShouldForbidEveryCache();
    }
}
