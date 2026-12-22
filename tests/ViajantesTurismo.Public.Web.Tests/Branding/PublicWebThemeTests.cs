using System.Text;
using ViajantesTurismo.Public.Web.Branding;
using SharedKernel.Blazor.Site.Theming;

namespace ViajantesTurismo.Public.Web.Tests.Branding;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class PublicWebThemeTests
{
    [Fact]
    public async Task Pages_link_the_site_and_theme_stylesheets_without_inline_styles_and_render_the_brand()
    {
        // Arrange
        await using var site = PublicSite.Branded(PublicWebThemeTestsHelpers.CreateBranding(
            logoUri: "/api/v1/public/branding/logo/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"));

        // Act
        using var response = await site.Get("/en/");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Text.ShouldContain("<link rel=\"stylesheet\" href=\"_content/PandaBear.SharedKernel.Blazor.Site/site.", StringComparison.Ordinal);
        response.Text.ShouldContain("<link rel=\"stylesheet\" href=\"public-site.", StringComparison.Ordinal);
        var theme = PublicBranding.Theme(PublicWebThemeTestsHelpers.CreateBranding());
        response.Text.ShouldContain($"<link rel=\"stylesheet\" href=\"/theme.css?v={SiteThemeStylesheet.Hash(theme)}\" />", StringComparison.Ordinal);
        response.Text.ShouldNotContain("<style", StringComparison.OrdinalIgnoreCase);
        response.Text.ShouldContain("<a href=\"/en/#main-content\" target=\"_top\" class=\"site-skip-link\">Skip to content</a>", StringComparison.Ordinal);
        response.Text.ShouldContain("<main id=\"main-content\" tabindex=\"-1\">", StringComparison.Ordinal);
        response.Text.ShouldContain("<nav class=\"site-nav\" aria-label=\"Main navigation\">", StringComparison.Ordinal);
        response.Text.ShouldContain("Camino Riders", StringComparison.Ordinal);
        response.Text.ShouldContain(
            "<img class=\"public-brand__logo\" src=\"/api/v1/public/branding/logo/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\" alt />",
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Theme_stylesheet_renders_the_brand_colours_and_fonts_as_the_site_theme()
    {
        // Arrange
        await using var site = PublicSite.Branded(PublicWebThemeTestsHelpers.CreateBranding());

        // Act
        using var response = await site.Get("/theme.css");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("text/css");
        response.Text.ShouldBe(SiteThemeStylesheet.Render(PublicBranding.Theme(PublicWebThemeTestsHelpers.CreateBranding())));
        response.Text.ShouldContain("--site-color-primary: light-dark(#112233, #93c5fd);", StringComparison.Ordinal);
        response.Text.ShouldContain("--site-color-accent: light-dark(#445566, #fbbf24);", StringComparison.Ordinal);
        response.Text.ShouldContain("--site-color-surface: light-dark(#ffffff, #111827);", StringComparison.Ordinal);
        response.Text.ShouldContain("--site-color-text: light-dark(#000000, #f3f4f6);", StringComparison.Ordinal);
        response.Text.ShouldContain("--site-h1-font-family: system-ui,", StringComparison.Ordinal);
        response.Text.ShouldContain("--site-body-font-family: system-ui,", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/images/\u0001logo.svg")]
    [InlineData("https://cdn.example/logo.svg")]
    [InlineData("http://cdn.example/logo.svg")]
    [InlineData("https://cdn.example/\u0001logo.svg")]
    [InlineData("/images\\logo.svg")]
    [InlineData("//cdn.example/logo.svg")]
    [InlineData("https:///logo.svg")]
    [InlineData("https://user:pass@cdn.example/logo.svg")]
    public async Task Pages_omit_an_unsafe_branding_logo(string candidate)
    {
        // Arrange
        await using var site = PublicSite.Branded(PublicWebThemeTestsHelpers.CreateBranding(logoUri: candidate));

        // Act
        using var response = await site.Get("/en/");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Text.ShouldNotContain("public-brand__logo", StringComparison.Ordinal);
        response.Text.ShouldContain("<span class=\"public-brand__mark\" aria-hidden=\"true\">CR</span>", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Theme_stylesheet_matches_allowed_fonts_ignoring_case()
    {
        // Arrange
        await using var site = PublicSite.Branded(PublicWebThemeTestsHelpers.CreateBranding(headingFont: "georgia", bodyFont: "verdana"));

        // Act
        using var response = await site.Get("/theme.css");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Text.ShouldContain("--site-h1-font-family: Georgia,", StringComparison.Ordinal);
        response.Text.ShouldContain("--site-body-font-family: system-ui,", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("failed")]
    [InlineData("empty")]
    [InlineData("malformed")]
    [InlineData("unsupported")]
    [InlineData("circuit-open")]
    [InlineData("timed-out")]
    public async Task Theme_stylesheet_and_pages_use_the_default_branding_when_branding_cannot_be_read(string failure)
    {
        // Arrange
        var brandingApi = new FakeBrandingApiClient
        {
            FailRequests = string.Equals(failure, "failed", StringComparison.Ordinal),
            ReturnEmptyResponse = string.Equals(failure, "empty", StringComparison.Ordinal),
            ReturnMalformedResponse = string.Equals(failure, "malformed", StringComparison.Ordinal),
            ReturnUnsupportedResponse = string.Equals(failure, "unsupported", StringComparison.Ordinal),
            OpenCircuit = string.Equals(failure, "circuit-open", StringComparison.Ordinal),
            TimeOut = string.Equals(failure, "timed-out", StringComparison.Ordinal)
        };
        await using var site = PublicSite.Start(branding: brandingApi);

        // Act
        using var stylesheetResponse = await site.Get("/theme.css");
        using var pageResponse = await site.Get("/en/");

        // Assert
        stylesheetResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        stylesheetResponse.Text.ShouldBe(SiteThemeStylesheet.Render(PublicBranding.Theme(PublicBranding.Defaults())));
        stylesheetResponse.Text.ShouldContain("--site-color-primary: light-dark(#0f766e,", StringComparison.Ordinal);
        stylesheetResponse.Text.ShouldContain("--site-h1-font-family: Georgia,", StringComparison.Ordinal);
        pageResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        pageResponse.Text.ShouldContain("Viajantes Turismo", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Theme_stylesheet_rejects_unsafe_branding_values_and_uses_safe_fallbacks()
    {
        // Arrange
        var brandingApi = new FakeBrandingApiClient();
        brandingApi.SetBranding(PublicWebThemeTestsHelpers.CreateBranding(
            primaryColor: "url(javascript:alert(1))",
            headingFont: "bad;font"));
        await using var site = PublicSite.Start(branding: brandingApi);

        // Act
        using var response = await site.Get("/theme.css");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Text.ShouldContain("--site-color-primary: light-dark(#0f766e,", StringComparison.Ordinal);
        response.Text.ShouldContain("--site-h1-font-family: Georgia,", StringComparison.Ordinal);
        response.Text.ShouldNotContain("javascript", StringComparison.Ordinal);
        response.Text.ShouldNotContain("bad;font", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Colours_that_break_text_contrast_render_the_default_theme()
    {
        // Arrange
        await using var site = PublicSite.Branded(PublicWebThemeTestsHelpers.CreateBranding(primaryColor: "#EEEEEE"));

        // Act
        using var response = await site.Get("/theme.css");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Text.ShouldBe(SiteThemeStylesheet.Render(PublicBranding.Theme(PublicBranding.Defaults())));
    }

    [Fact]
    public async Task The_versioned_theme_stylesheet_is_immutable_and_a_stale_version_is_not()
    {
        // Arrange
        var branding = PublicWebThemeTestsHelpers.CreateBranding();
        using var handler = new DelegateHttpMessageHandler(request =>
        {
            request.RequestUri.ShouldNotBeNull().AbsolutePath.ShouldBe("/api/v1/public/branding");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(branding) };
        });
        using var upstream = new HttpClient(handler, disposeHandler: false) { BaseAddress = new Uri("https://branding.example.test") };
        await using var site = PublicSite.Start(branding: new BrandingApiClient(upstream));
        var theme = PublicBranding.Theme(branding);
        var hash = SiteThemeStylesheet.Hash(theme);
        var css = SiteThemeStylesheet.Render(theme);

        // Act
        using var current = await site.Get($"/theme.css?v={hash}");
        using var stale = await site.Get("/theme.css?v=0000000000000000");


        // Assert
        current.StatusCode.ShouldBe(HttpStatusCode.OK);
        stale.StatusCode.ShouldBe(HttpStatusCode.OK);
        current.Content.Headers.ContentLength.ShouldBe(Encoding.UTF8.GetByteCount(css));
        current.Text.ShouldBe(css);
        stale.Text.ShouldBe(css);
        current.Headers.CacheControl.ShouldNotBeNull().ToString().ShouldBe("public, max-age=31536000, immutable");
        stale.Headers.CacheControl.ShouldNotBeNull().MaxAge.ShouldBe(TimeSpan.FromSeconds(60));
    }
}
