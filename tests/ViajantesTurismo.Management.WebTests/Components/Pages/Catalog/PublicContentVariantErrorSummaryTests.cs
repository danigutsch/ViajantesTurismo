using SharedKernel.Testing;
using CatalogContractConstants = ViajantesTurismo.Catalog.Contracts.Application.ContractConstants;
using PublicContent = ViajantesTurismo.Management.Web.Components.Pages.Catalog.PublicContent;

namespace ViajantesTurismo.Management.WebTests.Components.Pages.Catalog;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class PublicContentVariantErrorSummaryTests : BunitContext
{
    private readonly FakePublicContentApiClient publicContentApi = new();

    public PublicContentVariantErrorSummaryTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IPublicContentApiClient>(publicContentApi);
    }

    [Fact]
    public void A_language_title_over_its_length_limit_is_explained_in_the_error_summary()
    {
        // Arrange
        var cut = Render<PublicContent>();
        cut.WaitForState(() => cut.Markup.Contains("No public content entries yet", StringComparison.Ordinal), TimeSpan.FromSeconds(2));
        cut.Find("#content-key").Change("home.hero");
        cut.Find("#en-us-title").Change(new string('t', CatalogContractConstants.MaxNameLength + 1));
        cut.Find("#en-us-body").Change("Ride with us");
        cut.Find("#pt-br-title").Change("Bem-vindo");
        cut.Find("#pt-br-body").Change("Pedale conosco");

        // Act
        cut.Find("form").Submit();

        // Assert
        publicContentApi.SavedRequest.ShouldBeNull();
        var link = cut.FindAll("#error-summary a").ShouldHaveSingleItem();
        link.GetAttribute("href").ShouldNotBeNull().ShouldEndWith("#en-us-title", StringComparison.Ordinal);
        link.TextContent.ShouldBe($"en-US: The field Title must be a string with a maximum length of {CatalogContractConstants.MaxNameLength}.");
    }
}
