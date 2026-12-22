using TestTraits = ViajantesTurismo.Public.Web.Tests.Infrastructure.TestTraits;

namespace ViajantesTurismo.Public.Web.Tests.Hosting;

[Trait(TestTraitNames.CategoryName, TestTraitValues.EndpointCategory)]
[Trait(TestTraitNames.AreaName, TestTraits.PublicWebArea)]
[TestScope(TestScope.Integration)]
public sealed class PublicWebStartupTests
{
    [Fact]
    public async Task Production_host_fails_startup_when_sitemap_canonical_origin_is_missing()
    {
        // Arrange
        var canonicalOrigin = string.Empty;

        // Act
        var run = await PublicWebTestHost.RunProductionStartup(canonicalOrigin, TestContext.Current.CancellationToken);

        // Assert
        run.ShouldRefuseTheCanonicalOrigin();
    }

    [Fact]
    public async Task Production_host_fails_startup_when_sitemap_canonical_origin_is_invalid()
    {
        // Arrange
        var canonicalOrigin = "https://public.example.test/sitemap.xml";

        // Act
        var run = await PublicWebTestHost.RunProductionStartup(
            canonicalOrigin, TestContext.Current.CancellationToken);

        // Assert
        run.ShouldRefuseTheCanonicalOrigin();
    }
}
