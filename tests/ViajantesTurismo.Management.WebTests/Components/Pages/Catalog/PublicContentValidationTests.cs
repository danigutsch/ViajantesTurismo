using SharedKernel.Testing;
using CatalogContractConstants = ViajantesTurismo.Catalog.Contracts.Application.ContractConstants;
using PublicContent = ViajantesTurismo.Management.Web.Components.Pages.Catalog.PublicContent;

namespace ViajantesTurismo.Management.WebTests.Components.Pages.Catalog;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class PublicContentValidationTests : BunitContext
{
    private readonly FakePublicContentApiClient publicContentApi = new();

    public PublicContentValidationTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IPublicContentApiClient>(publicContentApi);
    }

    [Theory]
    [InlineData(CatalogContractConstants.MaxNameLength, true)]
    [InlineData(CatalogContractConstants.MaxNameLength + 1, false)]
    public void A_language_title_is_saved_only_within_its_length_limit(int titleLength, bool saved)
    {
        // Arrange
        var cut = Render<PublicContent>();
        cut.WaitForState(() => cut.Markup.Contains("No public content entries yet", StringComparison.Ordinal), TimeSpan.FromSeconds(2));
        cut.Find("#content-key").Change("home.hero");
        cut.Find("#en-us-title").Change(new string('t', titleLength));
        cut.Find("#en-us-body").Change("Ride with us");
        cut.Find("#pt-br-title").Change("Bem-vindo");
        cut.Find("#pt-br-body").Change("Pedale conosco");

        // Act
        cut.Find("form").Submit();

        // Assert
        cut.WaitForAssertion(() => cut.Markup.Contains("Public content saved", StringComparison.Ordinal).ShouldBe(saved));
        var wasSent = publicContentApi.SavedRequest is not null;
        wasSent.ShouldBe(saved);
    }

    [Fact]
    public void An_entry_without_language_variants_opens_with_blank_language_fields()
    {
        // Arrange
        publicContentApi.Content =
        [
            new PublicContentDto
            {
                Id = Guid.CreateVersion7(),
                Key = "home.legacy",
                SourceLanguage = PublicContentLanguageTags.PortugueseBrazil,
                PublicationState = "ReviewRequired",
                Variants = null!
            }
        ];
        var cut = Render<PublicContent>();
        cut.WaitForState(() => cut.Markup.Contains("home.legacy", StringComparison.Ordinal), TimeSpan.FromSeconds(2));

        // Act
        cut.Find("button.list-group-item").Click();

        // Assert
        cut.WaitForState(() => cut.Find("#content-key").GetAttribute("value") == "home.legacy", TimeSpan.FromSeconds(2));
        cut.Find("#source-language").GetAttribute("value").ShouldBe(PublicContentLanguageTags.PortugueseBrazil);
        string.IsNullOrEmpty(cut.Find("#en-us-title").GetAttribute("value")).ShouldBeTrue();
        string.IsNullOrEmpty(cut.Find("#pt-br-title").GetAttribute("value")).ShouldBeTrue();
    }
}
