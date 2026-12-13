using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using PhotoCredits = ViajantesTurismo.Management.Web.Components.Pages.Catalog.PhotoCredits;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class PhotoCreditsPageStateTests : BunitContext
{
    private readonly FakeCatalogToursApiClient catalogApi = new();
    private readonly FakePhotoCreditsApiClient creditsApi = new();

    public PhotoCreditsPageStateTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<ICatalogToursApiClient>(catalogApi);
        Services.AddSingleton<ICatalogPhotoCreditsApiClient>(creditsApi);
    }

    [Fact]
    public void Photos_that_cannot_be_read_are_not_reported_as_an_empty_tour()
    {
        // Arrange
        catalogApi.FailImagesWith = HttpOutcomeKind.TimedOut;

        // Act
        var cut = Render<PhotoCredits>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));

        // Assert
        cut.Find(".alert-danger").TextContent.ShouldBe("Photos could not be loaded. Try again later.");
        cut.FindAll("li button").ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Sunset over the ridge", "Riders on the ridge", "Sunset over the ridge")]
    [InlineData(" ", "Riders on the ridge", "Riders on the ridge")]
    [InlineData(null, "", "Decorative photo")]
    public void Each_photo_is_named_by_its_caption_then_its_description(string? caption, string altText, string expected)
    {
        // Arrange
        catalogApi.Images = [new CatalogMediaImageDto { Id = Guid.CreateVersion7(), AltText = altText, Caption = caption, ResponsiveVariants = [] }];

        // Act
        var cut = Render<PhotoCredits>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));

        // Assert
        cut.Find("ul[aria-label='Tour photos'] li").TextContent.ShouldContain(expected, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(HttpOutcomeKind.ValidationProblem, "Check the credit fields: the name is required and addresses must be absolute web addresses that match the license.")]
    [InlineData(HttpOutcomeKind.Conflict, "The credit could not be changed. Reload it and try again.")]
    public async Task A_refused_credit_change_explains_what_to_do(HttpOutcomeKind failure, string expected)
    {
        // Arrange
        catalogApi.Images = [new CatalogMediaImageDto { Id = Guid.CreateVersion7(), AltText = "Riders on the ridge", ResponsiveVariants = [] }];
        creditsApi.FailChangesWith = failure;
        var cut = Render<PhotoCredits>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        await cut.Find("li button").ClickAsync(new MouseEventArgs());
        await cut.Find("#creatorName").ChangeAsync(new ChangeEventArgs { Value = "Ana Silva" });

        // Act
        await cut.Find("#record-credit").ClickAsync(new MouseEventArgs());

        // Assert
        cut.Find(".alert-danger").TextContent.ShouldBe(expected);
        cut.FindAll(".alert-success").ShouldBeEmpty();
    }

    [Fact]
    public async Task A_photo_whose_credit_cannot_be_loaded_never_takes_the_credit_of_the_previous_photo()
    {
        // Arrange
        var first = Guid.CreateVersion7();
        var second = Guid.CreateVersion7();
        catalogApi.Images =
        [
            new CatalogMediaImageDto { Id = first, AltText = "Riders on the ridge", ResponsiveVariants = [] },
            new CatalogMediaImageDto { Id = second, AltText = "Village square", ResponsiveVariants = [] }
        ];
        creditsApi.Store(first, CatalogPhotoCreditStatus.Published, new CatalogPhotoCreditDto { CreatorName = "Ana Silva", WorkTitle = "The ridge" });
        var cut = Render<PhotoCredits>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        await cut.FindAll("li button")[0].ClickAsync(new MouseEventArgs());
        var firstName = cut.Find("#creatorName").GetAttribute("value");
        creditsApi.FailReadsWith = HttpOutcomeKind.TransportFailure;

        // Act
        await cut.FindAll("li button")[1].ClickAsync(new MouseEventArgs());

        // Assert
        firstName.ShouldBe("Ana Silva");
        cut.Find("#credit-heading").TextContent.ShouldBe("Credit for Village square");
        cut.Find("#creatorName").GetAttribute("value").ShouldBe(string.Empty);
        cut.Find("#workTitle").GetAttribute("value").ShouldBeNull();
        cut.Find("#record-credit").HasAttribute("disabled").ShouldBeTrue();
        cut.FindAll("#withdraw-credit").ShouldBeEmpty();
    }
}
