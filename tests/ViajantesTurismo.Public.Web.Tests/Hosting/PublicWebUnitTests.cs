using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Public.Web.Branding;
using ViajantesTurismo.Public.Web.Tests.Branding;

namespace ViajantesTurismo.Public.Web.Tests.Hosting;

[TestScope(TestScope.Unit)]
public sealed class PublicWebUnitTests
{
    [Fact]
    public void A_started_response_keeps_its_status_and_cache_headers()
    {
        // Arrange
        var context = new DefaultHttpContext();
        context.Features.Set<IHttpResponseFeature>(new StartedHttpResponseFeature());

        // Act
        PublicWebHttpCache.SetServiceUnavailableNoStore(context);
        PublicWebHttpCache.SetNoStore(context);

        // Assert
        context.Response.StatusCode.ShouldBe(StatusCodes.Status200OK);
        context.Response.Headers.CacheControl.Count.ShouldBe(0);
    }

    [Fact]
    public void A_response_that_has_not_started_becomes_a_non_cacheable_service_unavailable()
    {
        // Arrange
        var context = new DefaultHttpContext();

        // Act
        PublicWebHttpCache.SetServiceUnavailableNoStore(context);

        // Assert
        context.Response.StatusCode.ShouldBe(StatusCodes.Status503ServiceUnavailable);
        context.Response.Headers.CacheControl.ToString().ShouldContain("no-store", StringComparison.Ordinal);
    }

    [Fact]
    public void The_policy_admits_the_frames_of_a_tag_that_needs_them()
    {
        // Arrange
        var sources = TagSources.GoogleWithAdvertisingSignals();

        // Act
        var policy = PublicWebSecurityHeaders.ContentSecurityPolicy(sources);

        // Assert
        policy.ShouldEndWith("; frame-src 'self' https://www.googletagmanager.com", StringComparison.Ordinal);
    }

    [Fact]
    public void A_culture_outside_the_public_site_has_no_content_language()
    {
        // Arrange
        Action read = () => _ = PublicSiteCultures.ContentLanguage(ContentCulture.Restore("fr"));

        // Act
        var exception = read.ShouldThrow<ArgumentException>();

        // Assert
        exception.ParamName.ShouldBe("urlCulture");
    }

    [Theory]
    [InlineData("", "/pt/")]
    [InlineData("/en/gallery", "/pt/gallery")]
    public void Switching_language_keeps_the_page_and_falls_back_to_the_home_page(string path, string expected)
    {
        // Arrange
        var culture = PublicPageCulture.FromPath(new PathString(path));

        // Act
        var switched = culture.Switch(PublicSiteCultures.Portuguese);

        // Assert
        switched.ShouldBe(expected);
    }

    [Theory]
    [InlineData("/en/gallery", "?page=2", "/gallery?page=2")]
    [InlineData("/en", "?page=2", "/?page=2")]
    [InlineData("/en/gallery", "", "/gallery")]
    public void The_address_of_a_page_carries_the_query_of_its_request(string path, string query, string expected)
    {
        // Arrange
        var culture = PublicPageCulture.FromPath(new PathString(path));
        var request = new DefaultHttpContext { Request = { QueryString = new QueryString(query) } };

        // Act
        var address = culture.PageAddress(request);

        // Assert
        address.ShouldBe(expected);
    }

    [Fact]
    public void The_address_of_a_page_rendered_outside_a_request_has_no_query()
    {
        // Arrange
        var culture = PublicPageCulture.FromPath(new PathString("/pt/gallery"));

        // Act
        var address = culture.PageAddress(request: null);

        // Assert
        address.ShouldBe("/gallery");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_brand_name_falls_back_to_the_default(string? brandName)
    {
        // Arrange
        var defaults = PublicBranding.Defaults();
        var branding = PublicWebThemeTestsHelpers.CreateBranding(brandName: brandName);

        // Act
        var name = PublicBranding.BrandName(branding);
        var nameWithoutSettings = PublicBranding.BrandName(null);

        // Assert
        name.ShouldBe(defaults.BrandName);
        nameWithoutSettings.ShouldBe(defaults.BrandName);
    }

    [Fact]
    public void A_logo_is_rendered_only_for_a_local_root_relative_address()
    {
        // Arrange
        var missing = PublicWebThemeTestsHelpers.CreateBranding(logoUri: null);
        var remoteLogo = PublicWebThemeTestsHelpers.CreateBranding(logoUri: "https://cdn.example.test/logo.svg");
        var localLogo = PublicWebThemeTestsHelpers.CreateBranding(logoUri: " /branding/logo.svg ");

        // Act
        var withoutSettings = PublicBranding.Logo(null);
        var withoutLogo = PublicBranding.Logo(missing);
        var remote = PublicBranding.Logo(remoteLogo);
        var local = PublicBranding.Logo(localLogo);

        // Assert
        withoutSettings.ShouldBeNull();
        withoutLogo.ShouldBeNull();
        remote.ShouldBeNull();
        local.ShouldNotBeNull().Value.ShouldBe("/branding/logo.svg");
    }
}
