using SharedKernel.Testing.Web;

namespace ViajantesTurismo.Public.Web.Tests.Hosting;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class PublicWebPrivacyCatalogTests
{
    [Fact]
    public async Task A_site_without_a_configured_tracker_declares_only_the_consent_and_antiforgery_cookies()
    {
        // Arrange
        await using var site = PublicSite.Start();

        // Act
        var declared = PrivacyCatalogSnapshot.Render(site.PrivacyCatalog).ReplaceLineEndings("\n");

        // Assert
        declared.ShouldBe(ApprovedPrivacyCatalogs.WithoutTrackers);
    }

    [Fact]
    public async Task A_site_with_every_tracker_configured_declares_each_of_them()
    {
        // Arrange
        await using var site = PublicSite.WithEveryTracker();

        // Act
        var declared = PrivacyCatalogSnapshot.Render(site.PrivacyCatalog).ReplaceLineEndings("\n");

        // Assert
        declared.ShouldBe(ApprovedPrivacyCatalogs.WithEveryTracker);
    }
}
