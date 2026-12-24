using SharedKernel.Privacy;
using SharedKernel.Testing.Web;

namespace ViajantesTurismo.Public.Web.Tests.Hosting;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class PublicWebPrivacyCatalogTests
{
    [Fact]
    public async Task A_site_without_a_configured_tracker_declares_only_what_every_visit_needs()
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

    [Fact]
    public async Task A_site_with_only_umami_declares_that_page_views_need_consent_and_how_long_they_are_kept()
    {
        // Arrange
        await using var site = PublicSite.WithUmamiOnly();

        // Act
        var pageViews = site.PrivacyCatalog.Declarations.Where(static declaration => declaration.Feature == "Web analytics").ShouldHaveSingleItem();

        // Assert
        pageViews.RequiresConsent.ShouldBeTrue();
        pageViews.Category.ShouldBe(ConsentCategory.Analytics);
        pageViews.Retention.ShouldBe(RetentionPeriod.FromTimeSpan(TimeSpan.FromDays(396)));
        site.PrivacyCatalog.CategoriesRequiringConsent.ShouldBe([ConsentCategory.Analytics]);
    }
}
