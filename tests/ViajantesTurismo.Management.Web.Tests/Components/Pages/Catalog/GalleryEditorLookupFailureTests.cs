using System.Net;
using SharedKernel.HttpClients;
using SharedKernel.Testing;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class GalleryEditorLookupFailureTests : BunitContext
{
    private readonly FakeGalleryEditorApiClient catalog = new();

    public GalleryEditorLookupFailureTests()
    {
        this.UseGalleryEditorWithPreviews(catalog);
    }

    [Fact]
    public async Task Photos_on_a_later_page_that_cannot_be_loaded_are_reported_to_the_user()
    {
        // Arrange
        Guid[] photos = [.. Enumerable.Range(0, CatalogGalleryPhotoOptionsRequest.MaxPageSize + 1).Select(_ => Guid.CreateVersion7())];
        var laterPhoto = photos[^1];
        var failedLookups = 0;
        catalog.ServeGalleryOf(photos);
        catalog.PhotoHandler = async request =>
        {
            if (request.IncludedPhotoIds?.Contains(laterPhoto) == true)
            {
                failedLookups++;
                return HttpOutcomeMapper.Status<CatalogGalleryPhotoOptionsDto>(HttpOutcomeKind.TimedOut, HttpStatusCode.GatewayTimeout);
            }

            return await FakeGalleryEditorApiClient.CreatePhotoPage(request);
        };
        var cut = this.RenderGalleryEditor();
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
