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

    /// <summary>The page declares no canonical address and no social address.</summary>
    public static void ShouldNotPublishAnAddress(this SitePage page)
    {
        page.Text.ShouldNotContain("rel=\"canonical\"", StringComparison.Ordinal);
        page.Text.ShouldNotContain("property=\"og:url\"", StringComparison.Ordinal);
    }
}
