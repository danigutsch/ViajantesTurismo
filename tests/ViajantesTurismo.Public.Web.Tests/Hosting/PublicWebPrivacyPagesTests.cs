using Microsoft.Extensions.Options;

namespace ViajantesTurismo.Public.Web.Tests.Hosting;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class PublicWebPrivacyPagesTests
{
    [Theory]
    [InlineData("/en/cookies", "Cookie policy", "Strictly necessary")]
    [InlineData("/pt/cookies", "Política de cookies", "Estritamente necessários")]
    public async Task The_cookie_policy_lists_what_the_catalog_declares_in_the_language_of_the_page(string path, string heading, string category)
    {
        // Arrange
        await using var site = PublicSite.Start();

        // Act
        using var page = await site.Get(path);

        // Assert
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.DecodedText.ShouldContain(heading, StringComparison.Ordinal);
        page.DecodedText.ShouldContain(category, StringComparison.Ordinal);
        page.Text.ShouldContain("<code>consent</code>", StringComparison.Ordinal);
        page.Text.ShouldContain("<code>.AspNetCore.Antiforgery.</code>", StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_cookie_policy_follows_the_configured_features_without_an_edit()
    {
        // Arrange
        await using var plain = PublicSite.Start();
        await using var tracked = PublicSite.WithEveryTracker();

        // Act
        using var plainPolicy = await plain.Get("/en/cookies");
        using var trackedPolicy = await tracked.Get("/en/cookies");

        // Assert
        plainPolicy.Text.ShouldNotContain("<code>_ga</code>", StringComparison.Ordinal);
        plainPolicy.Text.ShouldNotContain("<code>_fbp</code>", StringComparison.Ordinal);
        trackedPolicy.Text.ShouldContain("<code>_ga</code>", StringComparison.Ordinal);
        trackedPolicy.Text.ShouldContain("<code>_fbp</code>", StringComparison.Ordinal);
        trackedPolicy.DecodedText.ShouldContain("Google LLC", StringComparison.Ordinal);
        trackedPolicy.DecodedText.ShouldContain("Meta Platforms, Inc.", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/en/cookies", "Withdraw consent")]
    [InlineData("/pt/cookies", "Retirar consentimento")]
    public async Task The_cookie_policy_lets_the_visitor_change_or_withdraw_consent(string path, string withdraw)
    {
        // Arrange
        await using var site = PublicSite.WithEveryTracker();

        // Act
        using var page = await site.Decide(path, "accept");

        // Assert
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Text.ShouldContain("id=\"cookie-preferences\"", StringComparison.Ordinal);
        page.Text.ShouldContain("/consent/save", StringComparison.Ordinal);
        page.DecodedText.ShouldContain(withdraw, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/en/privacy", "Privacy notice", "Who is responsible for your data", "Comissão Nacional de Proteção de Dados")]
    [InlineData("/pt/privacy", "Aviso de privacidade", "Quem é responsável pelos seus dados", "Comissão Nacional de Proteção de Dados")]
    public async Task The_privacy_notice_names_the_configured_controller_and_the_supervisory_authority(
        string path,
        string heading,
        string controllerHeading,
        string authority)
    {
        // Arrange
        await using var site = PublicSite.Start(configuration: PrivacyTestConfiguration.Controller);

        // Act
        using var page = await site.Get(path);

        // Assert
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.DecodedText.ShouldContain(heading, StringComparison.Ordinal);
        page.DecodedText.ShouldContain(controllerHeading, StringComparison.Ordinal);
        page.DecodedText.ShouldContain(PrivacyTestConfiguration.LegalName, StringComparison.Ordinal);
        page.Text.ShouldContain("href=\"mailto:" + PrivacyTestConfiguration.Email + "\"", StringComparison.Ordinal);
        page.DecodedText.ShouldContain(authority, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/en/privacy")]
    [InlineData("/pt/privacy")]
    public async Task The_privacy_notice_names_recipients_and_transfers_only_when_a_tracker_is_configured(string path)
    {
        // Arrange
        await using var plain = PublicSite.Start();
        await using var tracked = PublicSite.WithEveryTracker();

        // Act
        using var plainNotice = await plain.Get(path);
        using var trackedNotice = await tracked.Get(path);

        // Assert
        plainNotice.Text.ShouldNotContain("id=\"privacy-transfers\"", StringComparison.Ordinal);
        plainNotice.DecodedText.ShouldNotContain("Google LLC", StringComparison.Ordinal);
        trackedNotice.Text.ShouldContain("id=\"privacy-transfers\"", StringComparison.Ordinal);
        trackedNotice.DecodedText.ShouldContain("Google LLC", StringComparison.Ordinal);
        trackedNotice.DecodedText.ShouldContain("Meta Platforms, Inc.", StringComparison.Ordinal);
        trackedNotice.Text.ShouldContain("id=\"privacy-statistics\"", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/en/", "/en/cookies", "/en/privacy")]
    [InlineData("/pt/gallery", "/pt/cookies", "/pt/privacy")]
    public async Task Every_page_links_the_cookie_policy_and_the_privacy_notice_from_the_footer(string path, string policy, string notice)
    {
        // Arrange
        await using var site = PublicSite.Start();

        // Act
        using var page = await site.Get(path);

        // Assert
        page.Text.ShouldContain($"href=\"{policy}\"", StringComparison.Ordinal);
        page.Text.ShouldContain($"href=\"{notice}\"", StringComparison.Ordinal);
        page.Text.ShouldNotContain("#cookie-preferences", StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_footer_reopens_the_cookie_preferences_when_a_feature_needs_consent()
    {
        // Arrange
        await using var site = PublicSite.WithEveryTracker();

        // Act
        using var page = await site.Get("/en/");

        // Assert
        page.Text.ShouldContain("href=\"/en/cookies#cookie-preferences\"", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("PublicWeb:Privacy:Controller:LegalName", "")]
    [InlineData("PublicWeb:Privacy:Controller:TaxNumber", " ")]
    [InlineData("PublicWeb:Privacy:Controller:PostalAddress", "")]
    [InlineData("PublicWeb:Privacy:Controller:Email", "")]
    [InlineData("PublicWeb:Privacy:Controller:Email", "not-an-address")]
    public async Task Production_host_fails_startup_when_a_controller_detail_is_missing_or_invalid(string key, string value)
    {
        // Arrange
        var configuration = new Dictionary<string, string?> { [key] = value };
        await using var site = PublicSite.InProduction(configuration);

        // Act
        var failure = site.Factory.StartupFailure();

        // Assert
        _ = failure.ShouldBeOfType<OptionsValidationException>();
        failure.Message.ShouldContain("PublicWeb:Privacy:Controller", StringComparison.Ordinal);
        failure.Message.ShouldNotContain("not-an-address", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Production_host_starts_with_complete_controller_details()
    {
        // Arrange
        await using var site = PublicSite.InProduction();

        // Act
        using var page = await site.GetAsHost("/en/privacy", "localhost");

        // Assert
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.DecodedText.ShouldContain(PrivacyTestConfiguration.LegalName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Development_host_starts_without_controller_details_and_says_they_are_missing()
    {
        // Arrange
        await using var site = PublicSite.Start();

        // Act
        using var page = await site.Get("/en/privacy");

        // Assert
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.DecodedText.ShouldContain("not configured", StringComparison.Ordinal);
    }
}
