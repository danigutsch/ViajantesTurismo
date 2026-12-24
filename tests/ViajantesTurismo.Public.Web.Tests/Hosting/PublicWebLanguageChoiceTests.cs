using Microsoft.AspNetCore.Http;

namespace ViajantesTurismo.Public.Web.Tests.Hosting;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class PublicWebLanguageChoiceTests
{
    [Theory]
    [InlineData("/en/gallery", "pt-BR", "/pt/gallery")]
    [InlineData("/pt/group-bike-tours?page=2", "en-US", "/en/group-bike-tours?page=2")]
    [InlineData("/pt/", "en-US", "/en/")]
    public async Task Choosing_a_language_leads_to_the_same_page_in_that_language(string path, string language, string expected)
    {
        // Arrange
        await using var site = PublicSite.Start();
        site.WithoutFollowingRedirects();

        // Act
        using var answer = await site.ChooseLanguage(path, language);

        // Assert
        answer.ShouldRedirectTo(HttpStatusCode.Redirect, expected);
        answer.ShouldNotBeStored();
    }

    [Fact]
    public async Task Choosing_a_language_keeps_it_in_a_declared_cookie_for_the_browser_session()
    {
        // Arrange
        await using var site = PublicSite.Start();
        site.WithoutFollowingRedirects();
        site.OverHttps();

        // Act
        using var answer = await site.ChooseLanguage("/en/", "pt-BR");

        // Assert
        answer.Headers.GetValues("Set-Cookie").ShouldHaveSingleItem()
            .ShouldBe("culture-choice=pt; path=/; secure; samesite=lax; httponly");
        answer.ShouldSetOnlyDeclaredCookies(site.PrivacyCatalog);
    }

    [Fact]
    public async Task An_address_without_a_language_follows_the_chosen_language_over_the_browser_language()
    {
        // Arrange
        await using var site = PublicSite.Start();
        site.WithoutFollowingRedirects();
        using var choice = await site.ChooseLanguage("/en/", "pt-BR");
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/", UriKind.Relative));
        request.Headers.AcceptLanguage.ParseAdd("en-US");

        // Act
        using var answer = await site.Send(request);

        // Assert
        answer.ShouldRedirectTo(HttpStatusCode.Redirect, "/pt/");
        answer.Headers.Contains("Set-Cookie").ShouldBeFalse();
    }

    [Fact]
    public async Task A_choice_that_another_site_posts_is_refused_and_remembers_nothing()
    {
        // Arrange
        await using var site = PublicSite.Start();
        site.WithoutFollowingRedirects();

        // Act
        using var answer = await site.ChooseLanguage("/en/", "pt-BR", fetchSite: "cross-site");

        // Assert
        answer.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        answer.Headers.Contains("Set-Cookie").ShouldBeFalse();
    }

    [Fact]
    public async Task A_language_the_site_does_not_have_is_not_found_and_remembers_nothing()
    {
        // Arrange
        await using var site = PublicSite.Start();
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/language/fr?page=%2F", UriKind.Relative));

        // Act
        using var answer = await site.Send(request);

        // Assert
        answer.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        answer.Headers.Contains("Set-Cookie").ShouldBeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("?page=")]
    [InlineData("?page=gallery")]
    [InlineData("?page=https%3A%2F%2Fother.example%2F")]
    [InlineData("?page=%2F%2Fother.example%2F")]
    [InlineData("?page=%2F%5Cother.example")]
    [InlineData("?page=%2Fgallery%0D%0AX-Injected%3A1")]
    [InlineData("?page=%2F%C3%A9")]
    public async Task A_page_that_is_not_a_local_address_leads_to_the_home_page(string query)
    {
        // Arrange
        await using var site = PublicSite.Start();
        site.WithoutFollowingRedirects();
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/language/pt" + query, UriKind.Relative));

        // Act
        using var answer = await site.Send(request);

        // Assert
        answer.ShouldRedirectTo(HttpStatusCode.Redirect, "/pt/");
    }

    [Theory]
    [InlineData("?q=\u0001")]
    [InlineData("?q=\u007f")]
    public async Task A_query_that_is_no_valid_address_makes_the_switch_lead_to_the_home_page(string query)
    {
        // Arrange
        await using var site = PublicSite.Start();

        // Act
        var answer = await site.Factory.Server.SendAsync(
            context =>
            {
                context.Request.Path = "/en/privacy";
                context.Request.QueryString = new QueryString(query);
            },
            TestContext.Current.CancellationToken);

        // Assert
        answer.Response.StatusCode.ShouldBe(StatusCodes.Status200OK);
        using var reader = new StreamReader(answer.Response.Body);
        var content = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);
        content.ShouldContain("formaction=\"/language/pt?page=%2F\"", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/en/cookies")]
    [InlineData("/pt/cookies")]
    public async Task The_cookie_policy_lists_the_language_cookie(string path)
    {
        // Arrange
        await using var site = PublicSite.Start();

        // Act
        using var page = await site.Get(path);

        // Assert
        page.Text.ShouldContain("<code>culture-choice</code>", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/en/")]
    [InlineData("/pt/gallery")]
    [InlineData("/pt-BR/gallery")]
    [InlineData("/language/pt")]
    public async Task Visiting_an_address_never_remembers_a_language(string path)
    {
        // Arrange
        await using var site = PublicSite.Start();
        site.WithoutFollowingRedirects();

        // Act
        using var answer = await site.Get(path);

        // Assert
        answer.Headers.Contains("Set-Cookie").ShouldBeFalse();
    }
}
