namespace ViajantesTurismo.Management.Web.Tests;

/// <summary>Assertions on the security headers of a management web response.</summary>
internal static class SecurityHeaderAssertions
{
    /// <summary>Asserts the site's own content policy, framing refusal and content sniffing refusal.</summary>
    public static void ShouldCarryTheSitePolicyFramingAndSniffingHeaders(this HttpResponseMessage response)
    {
        response.Headers.GetValues("Content-Security-Policy").ShouldHaveSingleItem().ShouldContain("default-src 'self';", StringComparison.Ordinal);
        response.Headers.GetValues("X-Frame-Options").ShouldHaveSingleItem().ShouldBe("DENY");
        response.Headers.GetValues("X-Content-Type-Options").ShouldHaveSingleItem().ShouldBe("nosniff");
    }
}
