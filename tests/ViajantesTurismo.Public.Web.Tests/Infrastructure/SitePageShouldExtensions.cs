using SharedKernel.Privacy;
using SharedKernel.Testing.Web;

namespace ViajantesTurismo.Public.Web.Tests.Infrastructure;

/// <summary>Assertions about answers of the public site.</summary>
internal static class SitePageShouldExtensions
{
    /// <summary>The answer forbids storing it.</summary>
    public static void ShouldNotBeStored(this SitePage page)
        => page.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();

    /// <summary>The answer is service unavailable and forbids storing it.</summary>
    public static void ShouldBeUnavailableAndNotStored(this SitePage page)
    {
        page.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        page.ShouldNotBeStored();
    }

    /// <summary>The answer forbids storing it in the HTTP/1.1 and the HTTP/1.0 headers.</summary>
    public static void ShouldForbidEveryCache(this SitePage page)
    {
        page.ShouldNotBeStored();
        page.Headers.GetValues("Pragma").ShouldHaveSingleItem().ShouldBe("no-cache");
        var expires = page.Headers.NonValidated.TryGetValues("Expires", out var values)
            ? values
            : page.Content.Headers.NonValidated["Expires"];
        expires.ShouldHaveSingleItem().ShouldBe("Thu, 01 Jan 1970 00:00:00 GMT");
    }

    /// <summary>The answer redirects with <paramref name="status"/> to <paramref name="location"/>.</summary>
    public static void ShouldRedirectTo(this SitePage page, HttpStatusCode status, string location)
    {
        page.StatusCode.ShouldBe(status);
        page.Headers.Location.ShouldNotBeNull().OriginalString.ShouldBe(location);
    }

    /// <summary>The answer may be kept by a shared cache for the freshness of published content.</summary>
    public static void ShouldBeSharedFor(this SitePage page, TimeSpan freshness)
    {
        var cacheControl = page.Headers.CacheControl.ShouldNotBeNull();
        cacheControl.Public.ShouldBeTrue();
        cacheControl.MaxAge.ShouldBe(freshness);
    }

    /// <summary>The answer is not offered to shared caches.</summary>
    public static void ShouldNotBeShared(this SitePage page)
    {
        var isPublic = page.Headers.CacheControl?.Public ?? false;
        isPublic.ShouldBeFalse();
    }

    /// <summary>The answer tells caches that it depends on the visitor's cookies.</summary>
    public static void ShouldVaryByCookie(this SitePage page)
        => page.Headers.Vary.ShouldContain("Cookie");

    /// <summary>Every cookie the answer sets is declared in <paramref name="catalog"/>.</summary>
    public static void ShouldSetOnlyDeclaredCookies(this SitePage page, PrivacyCatalog catalog)
        => PrivacyAssertions.AllCookiesDeclared(page.Response, catalog);

    /// <summary>The page loads neither the Google tag script nor the Meta Pixel script.</summary>
    public static void ShouldLoadNoTrackerScript(this SitePage page)
    {
        page.Text.ShouldNotContain("googletagmanager.com", StringComparison.Ordinal);
        page.Text.ShouldNotContain("connect.facebook.net", StringComparison.Ordinal);
    }

    /// <summary>The page declares no canonical address and no social address.</summary>
    public static void ShouldNotPublishAnAddress(this SitePage page)
    {
        page.Text.ShouldNotContain("rel=\"canonical\"", StringComparison.Ordinal);
        page.Text.ShouldNotContain("property=\"og:url\"", StringComparison.Ordinal);
    }
}
