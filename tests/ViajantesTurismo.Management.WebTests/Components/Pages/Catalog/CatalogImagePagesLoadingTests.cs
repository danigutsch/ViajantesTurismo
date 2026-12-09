using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web;
using ViajantesTurismo.Management.Web.Components.Pages.Catalog;

namespace ViajantesTurismo.Management.WebTests.Components.Pages.Catalog;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class CatalogImagePagesLoadingTests : BunitContext
{
    private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public CatalogImagePagesLoadingTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton(HeldApi.Create<ICatalogToursApiClient>(new FakeCatalogToursApiClient(), _gate.Task));
        Services.AddSingleton<ICatalogPhotoCreditsApiClient>(new FakePhotoCreditsApiClient());
        Services.AddRouting();
        Services.AddSingleton<EndpointDataSource>(new DefaultEndpointDataSource(
            new RouteEndpoint(_ => Task.CompletedTask,
                RoutePatternFactory.Parse("/catalog/media/images/{id}/preview/{width}/{format}"), 0,
                new EndpointMetadataCollection(new EndpointNameMetadata(ManagementWebEndpoints.MediaPreviewByRenditionEndpointName)), "media")));
    }

    [Fact]
    public void The_accessibility_review_says_it_is_loading_until_the_images_arrive()
    {
        // Arrange
        // Act
        var cut = Render<ReviewImageAccessibility>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        var whileLoading = cut.Markup;
        _gate.SetResult();

        // Assert
        whileLoading.ShouldContain("Loading images...", StringComparison.Ordinal);
        whileLoading.ShouldNotContain("No images require accessibility review.", StringComparison.Ordinal);
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("No images require accessibility review.", StringComparison.Ordinal));
        cut.Markup.ShouldNotContain("Loading images...", StringComparison.Ordinal);
    }

    [Fact]
    public void The_photo_credits_say_they_are_loading_until_the_photos_arrive()
    {
        // Arrange
        // Act
        var cut = Render<PhotoCredits>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        var whileLoading = cut.Markup;
        var buttonsWhileLoading = cut.FindAll("li button").Count;
        _gate.SetResult();

        // Assert
        whileLoading.ShouldContain("Loading photos...", StringComparison.Ordinal);
        buttonsWhileLoading.ShouldBe(0);
        cut.WaitForAssertion(() => cut.Markup.ShouldNotContain("Loading photos...", StringComparison.Ordinal));
        cut.FindAll(".alert-danger").ShouldBeEmpty();
    }
}
