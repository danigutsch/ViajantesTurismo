namespace ViajantesTurismo.Public.Web.Tests.Hosting;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class PublicWebConsentTests
{
    [Theory]
    [InlineData("/en/")]
    [InlineData("/pt/cookies")]
    public async Task A_site_without_a_feature_that_needs_consent_asks_nothing_and_sets_no_cookie(string path)
    {
        // Arrange
        await using var site = PublicSite.Start();

        // Act
        using var page = await site.Get(path);

        // Assert
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Text.ShouldNotContain("consent-banner", StringComparison.Ordinal);
        page.Text.ShouldNotContain("/consent/accept", StringComparison.Ordinal);
        page.Headers.Contains("Set-Cookie").ShouldBeFalse();
        page.ShouldLoadNoTrackerScript();
    }

    [Theory]
    [InlineData("/en/", "Accept all", "Reject all")]
    [InlineData("/pt/", "Aceitar todos", "Rejeitar todos")]
    public async Task A_visitor_who_has_not_decided_is_asked_in_the_language_of_the_page(string path, string accept, string reject)
    {
        // Arrange
        await using var site = PublicSite.WithEveryTracker();

        // Act
        using var page = await site.Get(path);

        // Assert
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Text.ShouldContain("role=\"dialog\"", StringComparison.Ordinal);
        page.Text.ShouldContain("formaction=\"/consent/accept\"", StringComparison.Ordinal);
        page.Text.ShouldContain("formaction=\"/consent/reject\"", StringComparison.Ordinal);
        page.DecodedText.ShouldContain(accept, StringComparison.Ordinal);
        page.DecodedText.ShouldContain(reject, StringComparison.Ordinal);
    }

    [Fact]
    public async Task No_tracker_script_is_loaded_before_the_visitor_consents()
    {
        // Arrange
        await using var site = PublicSite.WithEveryTracker();

        // Act
        using var page = await site.Get("/en/");

        // Assert
        page.ShouldLoadNoTrackerScript();
        page.Text.ShouldContain("'analytics_storage':'denied'", StringComparison.Ordinal);
        page.Text.ShouldContain("fbq('consent','revoke')", StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_tracker_scripts_load_after_the_visitor_accepts()
    {
        // Arrange
        await using var site = PublicSite.WithEveryTracker();

        // Act
        using var page = await site.Decide("/en/", "accept");

        // Assert
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Text.ShouldNotContain("role=\"dialog\"", StringComparison.Ordinal);
        page.Text.ShouldContain("https://www.googletagmanager.com/gtag/js?id=" + PrivacyTestConfiguration.GoogleMeasurementId, StringComparison.Ordinal);
        page.Text.ShouldContain("https://connect.facebook.net/en_US/fbevents.js", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_visitor_who_rejects_is_not_asked_again_and_gets_no_tracker_script()
    {
        // Arrange
        await using var site = PublicSite.WithEveryTracker();

        // Act
        using var page = await site.Decide("/pt/", "reject");

        // Assert
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Text.ShouldNotContain("role=\"dialog\"", StringComparison.Ordinal);
        page.ShouldLoadNoTrackerScript();
    }

    [Theory]
    [InlineData("/en/")]
    [InlineData("/pt/group-bike-tours")]
    [InlineData("/en/group-bike-tours/camino-norte")]
    [InlineData("/pt/gallery")]
    [InlineData("/en/cookies")]
    [InlineData("/pt/cookies")]
    [InlineData("/en/privacy")]
    [InlineData("/pt/privacy")]
    [InlineData("/en/no-such-page")]
    [InlineData("/")]
    [InlineData("/theme.css")]
    [InlineData("/sitemap.xml")]
    [InlineData("/robots.txt")]
    public async Task Every_public_address_sets_only_declared_cookies(string path)
    {
        // Arrange
        var catalogApi = new FakePublicCatalogApiClient();
        catalogApi.AddTour(PublicTourTestData.CreateDetails("camino-norte", "Camino Norte"));
        await using var site = PublicSite.WithEveryTracker(catalog: catalogApi);

        // Act
        using var page = await site.Get(path);

        // Assert
        page.ShouldSetOnlyDeclaredCookies(site.PrivacyCatalog);
    }

    [Theory]
    [InlineData("accept")]
    [InlineData("reject")]
    public async Task A_consent_decision_sets_only_declared_cookies(string decision)
    {
        // Arrange
        await using var site = PublicSite.WithEveryTracker();
        site.WithoutFollowingRedirects();

        // Act
        using var answer = await site.Decide("/en/", decision);

        // Assert
        answer.ShouldRedirectTo(HttpStatusCode.SeeOther, "/en/");
        var cookies = string.Join('\n', answer.Headers.GetValues("Set-Cookie"));
        cookies.ShouldContain("consent=", StringComparison.Ordinal);
        answer.ShouldSetOnlyDeclaredCookies(site.PrivacyCatalog);
    }

    [Fact]
    public async Task A_page_view_reaches_umami_only_after_the_visitor_consented_to_analytics()
    {
        // Arrange
        using var umami = new UmamiRecorder();
        await using var site = PublicSite.WithEveryTracker(umami);
        site.AsABrowser();

        // Act
        using var undecided = await site.Get("/en/privacy");
        using var accepted = await site.Decide("/en/cookies", "accept");
        var firstPageView = await umami.NextPageView(TestContext.Current.CancellationToken);

        // Assert
        undecided.StatusCode.ShouldBe(HttpStatusCode.OK);
        accepted.StatusCode.ShouldBe(HttpStatusCode.OK);
        firstPageView.ShouldContain("/en/cookies", StringComparison.Ordinal);
        firstPageView.ShouldNotContain("/en/privacy", StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_policy_allows_only_the_site_itself_when_no_tracker_is_configured()
    {
        // Arrange
        await using var site = PublicSite.Start();

        // Act
        using var page = await site.Get("/en/privacy");

        // Assert
        var policy = page.Headers.GetValues("Content-Security-Policy").ShouldHaveSingleItem();
        policy.ShouldBe("default-src 'self'; base-uri 'self'; frame-ancestors 'none'; object-src 'none'; script-src 'self'; style-src 'self'; img-src 'self' data: https:; font-src 'self' data:; connect-src 'self'");
    }

    [Fact]
    public async Task The_policy_allows_the_tag_scripts_of_this_answer_when_a_tracker_is_configured()
    {
        // Arrange
        await using var site = PublicSite.WithEveryTracker();

        // Act
        using var page = await site.Get("/en/privacy");

        // Assert
        var policy = page.Headers.GetValues("Content-Security-Policy").ShouldHaveSingleItem();
        policy.ShouldContain("script-src 'self' 'nonce-", StringComparison.Ordinal);
        policy.ShouldNotContain("{nonce}", StringComparison.Ordinal);
        policy.ShouldNotContain("unsafe-inline", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_page_that_no_consent_changes_is_shared_for_the_freshness_of_published_content()
    {
        // Arrange
        await using var site = PublicSite.Start();

        // Act
        using var page = await site.Get("/en/privacy");

        // Assert
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.ShouldBeSharedFor(PublicWebHttpCache.PublishedContentFreshness);
    }

    [Fact]
    public async Task A_page_that_asks_for_consent_is_not_stored()
    {
        // Arrange
        await using var site = PublicSite.WithEveryTracker();

        // Act
        using var page = await site.Get("/en/privacy");

        // Assert
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.ShouldNotBeStored();
    }

    [Fact]
    public async Task A_page_of_a_visitor_who_decided_is_not_offered_to_shared_caches()
    {
        // Arrange
        await using var site = PublicSite.WithEveryTracker();

        // Act
        using var page = await site.Decide("/en/privacy", "accept");

        // Assert
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.ShouldNotBeShared();
    }
}
