using SharedKernel.Blazor;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;
using UploadImage = ViajantesTurismo.Management.Web.Components.Pages.Catalog.UploadImage;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.RepeatedCreates;

/// <summary>Covers an image upload that is sent again after the reply to an earlier attempt was lost.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class ImageUploadRepeatedCreateTests : BunitContext
{
    private static readonly Guid TourId = Guid.CreateVersion7();

    private readonly FakeCatalogToursApiClient catalogApi = new();

    public ImageUploadRepeatedCreateTests()
    {
        Services.AddUiFailureReporting();
        Services.AddSingleton<ICatalogToursApiClient>(catalogApi);
    }

    [Fact]
    public async Task An_image_sent_again_without_changes_is_reported_as_uploaded()
    {
        // Arrange
        var cut = Render<UploadImage>(parameters => parameters.Add(page => page.Id, TourId));
        await ImageUploadRepeatedCreateActions.LoseReply(cut, catalogApi);

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Find(".alert-success").TextContent.ShouldBe("Image uploaded and awaiting processing.");
        cut.FindAll("[role='alert']").ShouldBeEmpty();
    }

    [Theory]
    [InlineData("#altText")]
    [InlineData("#caption")]
    public async Task An_image_whose_text_changed_links_to_the_review_page_and_keeps_the_text(string field)
    {
        // Arrange
        var cut = Render<UploadImage>(parameters => parameters.Add(page => page.Id, TourId));
        await ImageUploadRepeatedCreateActions.LoseReply(cut, catalogApi);
        await cut.Find(field).ChangeAsync("Cyclists at the summit.");

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        var notice = cut.Find("[role='alert']");
        notice.TextContent.ShouldContain("An earlier version of this image description was saved. Your latest changes are not saved.", StringComparison.Ordinal);
        notice.QuerySelector("a").ShouldNotBeNull().GetAttribute("href").ShouldBe($"/catalog/tours/{TourId}/images/review");
        cut.Find(field).GetAttribute("value").ShouldBe("Cyclists at the summit.");
        cut.Find(field).HasAttribute("readonly").ShouldBeTrue();
        cut.Find(field).HasAttribute("disabled").ShouldBeFalse();
        cut.FindAll(".alert-success").ShouldBeEmpty();
        cut.Markup.ShouldContain("The image file is uploaded and awaiting processing.", StringComparison.Ordinal);
    }
}
