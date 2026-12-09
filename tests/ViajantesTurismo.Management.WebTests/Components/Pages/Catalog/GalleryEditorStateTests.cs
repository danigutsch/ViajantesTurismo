using System.Net;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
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
public sealed class GalleryEditorStateTests : BunitContext
{
    private readonly FakeGalleryEditorApiClient catalog = new();

    public GalleryEditorStateTests()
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

    [Theory]
    [InlineData(CatalogGalleryPlacementStatusDto.Pending, "The gallery change is queued.")]
    [InlineData(CatalogGalleryPlacementStatusDto.Applied, "The gallery change was applied.")]
    [InlineData(CatalogGalleryPlacementStatusDto.RejectedAfterPublication, "Publication prevented the queued change from being applied.")]
    [InlineData(CatalogGalleryPlacementStatusDto.ClosedByRetirement, "The tour was retired before the queued change was applied.")]
    public void The_latest_placement_outcome_is_announced(CatalogGalleryPlacementStatusDto status, string expected)
    {
        // Arrange
        var state = FakeGalleryEditorApiClient.LegacyState with
        {
            PhotoIds = [Guid.CreateVersion7()],
            Outcome = new CatalogGalleryPlacementOutcomeDto(Guid.CreateVersion7(), 1, status)
        };
        catalog.StateHandler = _ => Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, state));

        // Act
        var cut = Render<EditGallery>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));

        // Assert
        cut.FindAll("p[role='status']").ShouldHaveSingleItem(status => status.TextContent == expected);
    }

    [Theory]
    [InlineData(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound)]
    [InlineData(HttpOutcomeKind.Forbidden, HttpStatusCode.Forbidden)]
    public void A_gallery_that_cannot_be_read_offers_only_a_refresh(HttpOutcomeKind kind, HttpStatusCode status)
    {
        // Arrange
        catalog.StateHandler = _ => Task.FromResult(HttpOutcomeMapper.Status<CatalogGalleryEditorStateDto>(kind, status));

        // Act
        var cut = Render<EditGallery>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));

        // Assert
        cut.Find("[role='alert']").TextContent.ShouldBe("The gallery could not be loaded. Refresh to try again.");
        cut.FindAll("fieldset").ShouldBeEmpty();
        cut.FindAll("button").ShouldHaveSingleItem().TextContent.Trim().ShouldBe("Refresh gallery");
    }

    [Theory]
    [InlineData(false, 3, "Editing this gallery requires publication permission.")]
    [InlineData(true, 4, "Wait for the current gallery change to finish before editing.")]
    public void A_gallery_that_cannot_be_edited_now_explains_why(bool canEdit, long projectedVersion, string expected)
    {
        // Arrange
        var state = FakeGalleryEditorApiClient.LegacyState with
        {
            CanEditGallery = canEdit,
            ProjectedStreamVersion = projectedVersion
        };
        catalog.StateHandler = _ => Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, state));

        // Act
        var cut = Render<EditGallery>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));

        // Assert
        cut.Markup.ShouldContain(expected, StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("Initialize gallery", StringComparison.Ordinal);
        cut.FindAll("fieldset").ShouldBeEmpty();
    }

    [Fact]
    public void A_cover_outside_the_first_photos_is_loaded_with_them()
    {
        // Arrange
        var photo = Guid.CreateVersion7();
        var cover = Guid.CreateVersion7();
        var requested = new List<IReadOnlyList<Guid>>();
        var state = FakeGalleryEditorApiClient.LegacyState with
        {
            PhotoIds = [photo],
            CoverId = cover
        };
        catalog.StateHandler = _ => Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, state));
        catalog.PhotoHandler = async request =>
        {
            requested.Add([.. request.IncludedPhotoIds ?? []]);
            return await FakeGalleryEditorApiClient.CreatePhotoPage(request);
        };

        // Act
        var cut = Render<EditGallery>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));

        // Assert
        requested.ShouldHaveSingleItem().ShouldBe([photo, cover]);
        cut.FindAll("button[aria-label='Remove Gallery photo']").Count.ShouldBe(2);
    }

    [Fact]
    public void Selected_photos_that_cannot_be_loaded_leave_the_editor_closed()
    {
        // Arrange
        var state = FakeGalleryEditorApiClient.LegacyState with
        {
            PhotoIds = [Guid.CreateVersion7()]
        };
        catalog.StateHandler = _ => Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, state));
        catalog.PhotoHandler = _ => Task.FromResult(
            HttpOutcomeMapper.Status<CatalogGalleryPhotoOptionsDto>(HttpOutcomeKind.UnexpectedStatus, HttpStatusCode.InternalServerError));

        // Act
        var cut = Render<EditGallery>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));

        // Assert
        cut.Find("[role='alert']").TextContent.ShouldBe("The selected photos could not be loaded. Refresh to try again.");
        cut.FindAll("fieldset").ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true, "Late photo")]
    [InlineData(false, null)]
    public void A_photo_missing_from_the_first_read_is_looked_up_again(bool lookupSucceeds, string? expectedLabel)
    {
        // Arrange
        var photo = Guid.CreateVersion7();
        var reads = 0;
        var state = FakeGalleryEditorApiClient.LegacyState with
        {
            PhotoIds = [photo]
        };
        catalog.StateHandler = _ => Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, state));
        catalog.PhotoHandler = _ => Task.FromResult(++reads switch
        {
            1 => HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new CatalogGalleryPhotoOptionsDto([], 0)),
            _ when lookupSucceeds => HttpOutcomeMapper.Succeeded(HttpStatusCode.OK,
                new CatalogGalleryPhotoOptionsDto([new CatalogGalleryPhotoOptionDto(photo, "Late photo", null, null)], 1)),
            _ => HttpOutcomeMapper.Status<CatalogGalleryPhotoOptionsDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound)
        });

        // Act
        var cut = Render<EditGallery>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));

        // Assert
        reads.ShouldBe(2);
        cut.FindAll("button[aria-label='Remove Late photo']").Count.ShouldBe(expectedLabel is null ? 0 : 1);
    }

    [Fact]
    public async Task A_photo_found_in_the_library_is_saved_after_the_existing_photos()
    {
        // Arrange
        var existing = Guid.CreateVersion7();
        var found = Guid.CreateVersion7();
        var state = FakeGalleryEditorApiClient.LegacyState with
        {
            PhotoIds = [existing]
        };
        catalog.StateHandler = _ => Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, state));
        catalog.PhotoHandler = async request => request.IncludedPhotoIds is null
            ? HttpOutcomeMapper.Succeeded(HttpStatusCode.OK,
                new CatalogGalleryPhotoOptionsDto([new CatalogGalleryPhotoOptionDto(found, "Library photo", null, null)], 1))
            : await FakeGalleryEditorApiClient.CreatePhotoPage(request);
        var cut = Render<EditGallery>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));

        // Act
        await cut.Find("#gallery-photos-find").ClickAsync();
        await cut.Find("#gallery-photos-result-1").ClickAsync();
        var save = cut.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Save gallery");
        await save.ClickAsync();

        // Assert
        var request = catalog.PlacementRequests.ShouldHaveSingleItem();
        request.PhotoIds.ShouldBe([existing, found]);
        request.CoverId.ShouldBeNull();
    }

    [Fact]
    public async Task A_failed_library_search_is_reported_on_the_page_and_keeps_the_editor()
    {
        // Arrange
        var state = FakeGalleryEditorApiClient.LegacyState with
        {
            PhotoIds = [Guid.CreateVersion7()]
        };
        catalog.StateHandler = _ => Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, state));
        catalog.PhotoHandler = async request => request.IncludedPhotoIds is null
            ? HttpOutcomeMapper.Status<CatalogGalleryPhotoOptionsDto>(HttpOutcomeKind.TimedOut, HttpStatusCode.GatewayTimeout)
            : await FakeGalleryEditorApiClient.CreatePhotoPage(request);
        var cut = Render<EditGallery>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));

        // Act
        await cut.Find("#gallery-photos-find").ClickAsync();

        // Assert
        cut.FindAll("div.alert-danger[role='alert']").ShouldHaveSingleItem()
            .TextContent.ShouldBe("The photo library could not be searched. Try again.");
        cut.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Save gallery");
    }

    [Fact]
    public async Task A_cover_chosen_from_the_gallery_photos_is_saved()
    {
        // Arrange
        var photo = Guid.CreateVersion7();
        var searches = new List<CatalogGalleryPhotoOptionsRequest>();
        var state = FakeGalleryEditorApiClient.LegacyState with
        {
            PhotoIds = [photo]
        };
        catalog.StateHandler = _ => Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, state));
        catalog.PhotoHandler = async request =>
        {
            searches.Add(request);
            return await FakeGalleryEditorApiClient.CreatePhotoPage(request);
        };
        var cut = Render<EditGallery>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));

        // Act
        await cut.Find("#gallery-cover-find").ClickAsync();
        await cut.Find("#gallery-cover-result-1").ClickAsync();
        var save = cut.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Save gallery");
        await save.ClickAsync();

        // Assert
        searches[^1].IncludedPhotoIds.ShouldBe([photo]);
        searches[^1].Query.ShouldBe(string.Empty);
        catalog.PlacementRequests.ShouldHaveSingleItem().CoverId.ShouldBe(photo);
    }

    [Fact]
    public async Task Removing_the_cover_photo_from_the_gallery_clears_the_cover()
    {
        // Arrange
        var photo = Guid.CreateVersion7();
        var state = FakeGalleryEditorApiClient.LegacyState with
        {
            PhotoIds = [photo],
            CoverId = photo
        };
        catalog.StateHandler = _ => Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, state));
        var cut = Render<EditGallery>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));

        // Act
        await cut.Find("#gallery-photos-remove-1").ClickAsync();
        var coverPickers = cut.FindAll("#gallery-cover").Count;
        var save = cut.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Save gallery");
        await save.ClickAsync();

        // Assert
        coverPickers.ShouldBe(0);
        var request = catalog.PlacementRequests.ShouldHaveSingleItem();
        request.PhotoIds.ShouldBeEmpty();
        request.CoverId.ShouldBeNull();
    }

    [Fact]
    public async Task An_unchanged_gallery_is_not_saved_by_a_forged_click()
    {
        // Arrange
        var state = FakeGalleryEditorApiClient.LegacyState with
        {
            PhotoIds = [Guid.CreateVersion7()]
        };
        catalog.StateHandler = _ => Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, state));
        var cut = Render<EditGallery>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        var save = cut.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Save gallery");

        // Act
        await save.TriggerEventAsync("onclick", new MouseEventArgs());

        // Assert
        save.HasAttribute("disabled").ShouldBeTrue();
        catalog.PlacementRequests.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_second_initialization_is_ignored_while_the_first_is_pending()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var response = new TaskCompletionSource<HttpOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = 0;
        catalog.InitializeHandler = _ =>
        {
            requests++;
            started.TrySetResult();
            return response.Task;
        };
        var cut = Render<EditGallery>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));
        var initialize = cut.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Initialize gallery");

        // Act
        var pending = initialize.ClickAsync();
        await FakeGalleryEditorApiClient.ReleaseAfter(async () =>
        {
            await started.Task.WaitAsync(ct);
            var repeated = cut.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Initialize gallery");
            await repeated.TriggerEventAsync("onclick", new MouseEventArgs());
        }, () => response.TrySetResult(HttpOutcomeMapper.Status(HttpOutcomeKind.Conflict, HttpStatusCode.Conflict)));
        await pending;

        // Assert
        requests.ShouldBe(1);
        cut.Find("[role='alert']").TextContent.ShouldBe("The gallery could not be initialized. Refresh to check its state.");
    }

    [Theory]
    [InlineData(320, "image/webp", true)]
    [InlineData(320, "application/pdf", false)]
    [InlineData(null, "image/webp", false)]
    public void A_photo_preview_is_shown_only_for_a_known_raster_rendition(int? width, string contentType, bool expected)
    {
        // Arrange
        var photo = Guid.CreateVersion7();
        var state = FakeGalleryEditorApiClient.LegacyState with
        {
            PhotoIds = [photo]
        };
        catalog.StateHandler = _ => Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, state));
        catalog.PhotoHandler = _ => Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK,
            new CatalogGalleryPhotoOptionsDto([new CatalogGalleryPhotoOptionDto(photo, "Previewed photo", width, contentType)], 1)));

        // Act
        var cut = Render<EditGallery>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));

        // Assert
        var previews = cut.FindAll("#gallery-photos img").Select(image => image.GetAttribute("src")).ToArray();
        previews.ShouldBe(expected ? [$"/catalog/media/images/{photo}/preview/320/webp"] : []);
    }
}
