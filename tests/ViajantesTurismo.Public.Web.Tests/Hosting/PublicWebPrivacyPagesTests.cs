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
    [InlineData("/en/privacy", "Privacy notice", "Who is responsible for your data", "Company number")]
    [InlineData("/pt/privacy", "Aviso de privacidade", "Quem é responsável pelos seus dados", "Número da empresa")]
    public async Task The_privacy_notice_states_the_configured_operator_in_the_language_of_the_page(
        string path,
        string heading,
        string controllerHeading,
        string identification)
    {
        // Arrange
        await using var site = PublicSite.WithOperatorProfile();

        // Act
        using var page = await site.Get(path);

        // Assert
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.DecodedText.ShouldContain(heading, StringComparison.Ordinal);
        page.DecodedText.ShouldContain(controllerHeading, StringComparison.Ordinal);
        page.DecodedText.ShouldContain(PrivacyTestConfiguration.LegalName, StringComparison.Ordinal);
        page.DecodedText.ShouldContain(identification, StringComparison.Ordinal);
        page.Text.ShouldContain("href=\"mailto:" + PrivacyTestConfiguration.Email + "\"", StringComparison.Ordinal);
        page.Text.ShouldContain("href=\"" + PrivacyTestConfiguration.ComplaintAddress + "\"", StringComparison.Ordinal);
        page.Text.ShouldNotContain("privacy-notice__missing", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/en/privacy")]
    [InlineData("/pt/privacy")]
    public async Task The_privacy_notice_names_recipients_transfers_and_statistics_only_when_a_tracker_is_configured(string path)
    {
        // Arrange
        await using var plain = PublicSite.Start();
        await using var tracked = PublicSite.WithEveryTracker();

        // Act
        using var plainNotice = await plain.Get(path);
        using var trackedNotice = await tracked.Get(path);

        // Assert
        plainNotice.Text.ShouldNotContain("id=\"privacy-notice-transfers\"", StringComparison.Ordinal);
        plainNotice.Text.ShouldNotContain("id=\"privacy-notice-withdrawal\"", StringComparison.Ordinal);
        plainNotice.Text.ShouldNotContain("id=\"privacy-statistics\"", StringComparison.Ordinal);
        plainNotice.DecodedText.ShouldNotContain("Google LLC", StringComparison.Ordinal);
        trackedNotice.Text.ShouldContain("id=\"privacy-notice-transfers\"", StringComparison.Ordinal);
        trackedNotice.Text.ShouldContain("id=\"privacy-notice-withdrawal\"", StringComparison.Ordinal);
        trackedNotice.Text.ShouldContain("id=\"privacy-statistics\"", StringComparison.Ordinal);
        trackedNotice.DecodedText.ShouldContain("Google LLC", StringComparison.Ordinal);
        trackedNotice.DecodedText.ShouldContain("Meta Platforms, Inc.", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/en/privacy", "13 months", "Daily totals")]
    [InlineData("/pt/privacy", "13 meses", "totais diários")]
    public async Task The_privacy_notice_states_how_long_visit_records_and_anonymous_totals_are_kept(string path, string period, string totals)
    {
        // Arrange
        await using var site = PublicSite.WithUmamiOnly();

        // Act
        using var page = await site.Get(path);

        // Assert
        page.DecodedText.ShouldContain(period, StringComparison.Ordinal);
        page.DecodedText.ShouldContain(totals, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/en/cookies", "13 months")]
    [InlineData("/pt/cookies", "13 meses")]
    public async Task The_cookie_policy_states_how_long_visit_records_are_kept(string path, string period)
    {
        // Arrange
        await using var site = PublicSite.WithUmamiOnly();

        // Act
        using var page = await site.Get(path);

        // Assert
        page.DecodedText.ShouldContain(period, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/pt/cookies")]
    [InlineData("/pt/privacy")]
    public async Task Portuguese_pages_show_no_declared_text_in_english(string path)
    {
        // Arrange
        await using var site = PublicSite.WithEveryTracker();
        var declaredInEnglish = DeclaredTexts.Of(site.PrivacyCatalog);

        // Act
        using var page = await site.Get(path);

        // Assert
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        var shown = declaredInEnglish.Where(text => page.DecodedText.Contains(text, StringComparison.Ordinal));
        shown.ShouldBeEmpty();
    }

    [Fact]
    public async Task The_privacy_notice_in_english_shows_every_purpose_and_data_category_as_declared()
    {
        // Arrange
        await using var site = PublicSite.WithEveryTracker();
        var declared = DeclaredTexts.OfProcessing(site.PrivacyCatalog);

        // Act
        using var page = await site.Get("/en/privacy");

        // Assert
        var missing = declared.Where(text => !page.DecodedText.Contains(text, StringComparison.Ordinal));
        missing.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("/en/cookies", "Cookie policy")]
    [InlineData("/pt/privacy", "Aviso de privacidade")]
    [InlineData("/en/gallery", "Gallery")]
    [InlineData("/pt/group-bike-tours", "Viagens de bicicleta em grupo")]
    [InlineData("/en/group-bike-tours/no-such-tour", "Page not found")]
    public async Task The_document_title_ends_with_the_configured_brand(string path, string title)
    {
        // Arrange
        await using var site = PublicSite.Branded(new BrandingSettingsDto { BrandName = "Example Tours" });

        // Act
        using var page = await site.Get(path);

        // Assert
        page.DecodedText.ShouldContain($"<title>{title} - Example Tours</title>", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/en/", "Company number")]
    [InlineData("/pt/gallery", "Número da empresa")]
    public async Task Every_page_shows_the_configured_identification_of_the_operator_in_the_footer(string path, string label)
    {
        // Arrange
        await using var site = PublicSite.WithOperatorProfile();

        // Act
        using var page = await site.Get(path);

        // Assert
        page.DecodedText.ShouldContain($"<dt>{label}</dt><dd>12345678</dd>", StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_footer_has_no_identification_block_when_none_is_configured()
    {
        // Arrange
        await using var site = PublicSite.Start();

        // Act
        using var page = await site.Get("/en/");

        // Assert
        page.Text.ShouldNotContain("public-footer-identification", StringComparison.Ordinal);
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
    [InlineData("OperatorProfile:LegalName", "")]
    [InlineData("OperatorProfile:PostalAddress", " ")]
    [InlineData("OperatorProfile:Email", "not-an-address")]
    [InlineData("OperatorProfile:LegalBases:2:Feature", "Another feature")]
    [InlineData("OperatorProfile:LegalBases:3:Feature", "Another feature")]
    public async Task Production_host_fails_startup_when_the_operator_profile_is_incomplete_or_invalid(string key, string value)
    {
        // Arrange
        var configuration = new Dictionary<string, string?> { [key] = value };
        await using var site = PublicSite.InProduction(configuration);

        // Act
        var failure = site.Factory.StartupFailure();

        // Assert
        _ = failure.ShouldBeOfType<OptionsValidationException>();
        failure.Message.ShouldContain("OperatorProfile:", StringComparison.Ordinal);
        failure.Message.ShouldNotContain("not-an-address", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Production_host_fails_startup_when_a_tracker_sends_data_abroad_without_a_configured_safeguard()
    {
        // Arrange
        await using var site = PublicSite.InProduction(PrivacyTestConfiguration.EveryTracker);

        // Act
        var failure = site.Factory.StartupFailure();

        // Assert
        _ = failure.ShouldBeOfType<OptionsValidationException>();
        failure.Message.ShouldContain("OperatorProfile:Transfers", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Production_host_with_every_tracker_starts_when_each_recipient_has_a_safeguard()
    {
        // Arrange
        await using var site = PublicSite.InProduction(PrivacyTestConfiguration.EveryTrackerWithSafeguards);

        // Act
        using var page = await site.GetAsHost("/en/privacy", "localhost");

        // Assert
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Text.ShouldNotContain("privacy-notice__missing", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Production_host_starts_with_a_complete_operator_profile()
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
    public async Task Development_host_starts_without_an_operator_profile_and_marks_what_is_missing()
    {
        // Arrange
        await using var site = PublicSite.Start();

        // Act
        using var page = await site.Get("/en/privacy");

        // Assert
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Text.ShouldContain("privacy-notice__missing", StringComparison.Ordinal);
    }
}
