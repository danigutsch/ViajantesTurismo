using ViajantesTurismo.Public.Web.Branding;

namespace ViajantesTurismo.Public.Web.Tests.Branding;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class PublicBrandLogoEndpointTests
{
    private static readonly string Hash = new('a', 64);
    private static readonly string LogoPath = $"/api/v1/public/branding/logo/{Hash}";
    private static readonly byte[] Logo = [1, 2, 3, 4];

    [Fact]
    public async Task The_address_the_pages_use_serves_the_stored_logo_as_an_immutable_file()
    {
        // Arrange
        using var upstream = new DelegateHttpMessageHandler(static request =>
        {
            request.RequestUri.ShouldNotBeNull().AbsolutePath.ShouldBe(LogoPath);
            return PublicBrandLogoUpstream.WebP(Logo);
        });
        await using var root = PublicWebTestHost.CreateFactory();
        await using var factory = PublicBrandLogoUpstream.Use(root, upstream);
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri(LogoPath, UriKind.Relative), TestContext.Current.CancellationToken);
        var content = await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        content.ShouldBe(Logo);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("image/webp");
        response.Headers.GetValues("X-Content-Type-Options").ShouldHaveSingleItem().ShouldBe("nosniff");
        response.Headers.CacheControl.ShouldNotBeNull().ToString().ShouldBe("public, max-age=31536000, immutable");
        response.Headers.ETag.ShouldNotBeNull().Tag.ShouldBe($"\"{Hash}\"");
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.TooManyRequests, HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Forbidden, HttpStatusCode.ServiceUnavailable)]
    public async Task A_logo_that_cannot_be_read_is_not_cached(HttpStatusCode upstreamStatus, HttpStatusCode expectedStatus)
    {
        // Arrange
        using var upstream = new DelegateHttpMessageHandler(_ => new HttpResponseMessage(upstreamStatus));
        await using var root = PublicWebTestHost.CreateFactory();
        await using var factory = PublicBrandLogoUpstream.Use(root, upstream);
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri(LogoPath, UriKind.Relative), TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(expectedStatus);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
    }

    [Fact]
    public async Task A_logo_larger_than_a_stored_logo_can_be_is_refused()
    {
        // Arrange
        using var upstream = new DelegateHttpMessageHandler(static _ => PublicBrandLogoUpstream.WebP(new byte[PublicBrandLogoClient.MaxLogoBytes + 1]));
        await using var root = PublicWebTestHost.CreateFactory();
        await using var factory = PublicBrandLogoUpstream.Use(root, upstream);
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri(LogoPath, UriKind.Relative), TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
    }

    [Theory]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("gggggggggggggggggggggggggggggggggggggggggggggggggggggggggggggggg")]
    [InlineData("aaaa")]
    public async Task An_address_that_is_not_a_content_hash_is_not_found_without_asking_catalog(string candidate)
    {
        // Arrange
        var requests = 0;
        using var upstream = new DelegateHttpMessageHandler(_ =>
        {
            requests++;
            return PublicBrandLogoUpstream.WebP(Logo);
        });
        await using var root = PublicWebTestHost.CreateFactory();
        await using var factory = PublicBrandLogoUpstream.Use(root, upstream);
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync(
            new Uri($"/api/v1/public/branding/logo/{candidate}", UriKind.Relative), TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        requests.ShouldBe(0);
    }
}
