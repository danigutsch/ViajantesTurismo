using System.Net;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using SharedKernel.Blazor;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web;
using ViajantesTurismo.Management.Web.Components.Pages.Catalog;

namespace ViajantesTurismo.Management.WebTests.Components.Pages.Catalog;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class GalleryEditorLookupFailureTests : BunitContext
{
    private readonly FakeGalleryEditorApiClient catalog = new();

    public GalleryEditorLookupFailureTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddRouting();
        Services.AddSingleton<EndpointDataSource>(new DefaultEndpointDataSource(
            new RouteEndpoint(_ => Task.CompletedTask,
                RoutePatternFactory.Parse("/catalog/media/images/{id}/preview/{width}/{format}"), 0,
                new EndpointMetadataCollection(new EndpointNameMetadata(ManagementWebEndpoints.MediaPreviewByRenditionEndpointName)), "media")));
        Services.AddUiFailureReporting();
        Services.AddSingleton<ICatalogGalleryEditorApiClient>(catalog);
        SetRendererInfo(new RendererInfo("Server", true));
    }

    [Fact]
    public async Task Photos_on_a_later_page_that_cannot_be_loaded_are_reported_to_the_user()
    {
        // Arrange
        Guid[] photos = [.. Enumerable.Range(0, CatalogGalleryPhotoOptionsRequest.MaxPageSize + 1).Select(_ => Guid.CreateVersion7())];
        var laterPhoto = photos[^1];
        var failedLookups = 0;
        var state = FakeGalleryEditorApiClient.LegacyState with
        {
            PhotoIds = photos
        };
        catalog.StateHandler = _ => Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, state));
        catalog.PhotoHandler = async request =>
        {
            if (request.IncludedPhotoIds?.Contains(laterPhoto) == true)
            {
                failedLookups++;
                return HttpOutcomeMapper.Status<CatalogGalleryPhotoOptionsDto>(HttpOutcomeKind.TimedOut, HttpStatusCode.GatewayTimeout);
            }

            return await FakeGalleryEditorApiClient.CreatePhotoPage(request);
        };
        var cut = Render<EditGallery>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        var alertsAfterLoad = cut.FindAll("div.alert-danger[role='alert']").Count;

        // Act
        await cut.Find("#gallery-photos-next").ClickAsync();

        // Assert
        alertsAfterLoad.ShouldBe(0);
        failedLookups.ShouldBe(1);
        cut.FindAll("div.alert-danger[role='alert']").ShouldHaveSingleItem()
            .TextContent.ShouldBe("The selected photos could not be loaded. Refresh to try again.");
    }
}
