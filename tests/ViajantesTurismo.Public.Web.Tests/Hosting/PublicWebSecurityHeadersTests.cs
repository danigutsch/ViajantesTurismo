namespace ViajantesTurismo.Public.Web.Tests.Hosting;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class PublicWebSecurityHeadersTests
{
    [Fact]
    public async Task Public_web_root_emits_security_headers()
    {
        // Arrange
        await using var site = PublicSite.Start();

        // Act
        using var response = await site.Get("/");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.GetValues("Content-Security-Policy").ShouldHaveSingleItem().ShouldContain("default-src 'self'", StringComparison.Ordinal);
        response.Headers.GetValues("X-Frame-Options").ShouldHaveSingleItem().ShouldBe("DENY");
        response.Headers.GetValues("Referrer-Policy").ShouldHaveSingleItem().ShouldBe("no-referrer");
        response.Headers.GetValues("X-Content-Type-Options").ShouldHaveSingleItem().ShouldBe("nosniff");
        response.Headers.GetValues("Permissions-Policy").ShouldHaveSingleItem().ShouldContain("camera=()", StringComparison.Ordinal);
    }
}
