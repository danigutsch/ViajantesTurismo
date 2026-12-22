using System.Net;
using Microsoft.AspNetCore.Components.Web;
using SharedKernel.Blazor;
using SharedKernel.HttpClients;
using SharedKernel.Testing;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class GalleryEditorNavigationTests : BunitContext
{
    private readonly FakeGalleryEditorApiClient catalog = new();

    public GalleryEditorNavigationTests()
    {
        this.UseGalleryEditor(catalog);
    }

    [Fact]
    public async Task Earlier_gallery_read_cannot_replace_a_return_visit_to_the_same_tour()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var tour = Guid.CreateVersion7();
        var otherTour = Guid.CreateVersion7();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var response = new TaskCompletionSource<HttpOutcome<CatalogGalleryEditorStateDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var visits = 0;
        catalog.StateHandler = id =>
        {
            if (id == tour && ++visits == 1)
            {
                started.TrySetResult();
                return response.Task;
            }

            var state = id == tour
                ? FakeGalleryEditorApiClient.EmptyState with
                {
                    IsRetired = true
                }
                : FakeGalleryEditorApiClient.EmptyState;
            return Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, state));
        };
        var cut = this.RenderGalleryEditor(otherTour);

        // Act
        var pending = cut.ShowTour(tour);
        await FakeGalleryEditorApiClient.ReleaseAfter(async () =>
        {
            await started.Task.WaitAsync(ct);
            await cut.ShowTour(otherTour);
            await cut.ShowTour(tour);
        }, () => response.TrySetResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, FakeGalleryEditorApiClient.EmptyState)));
        await pending;

        // Assert
        cut.Markup.ShouldContain("This tour has been retired.", StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("Initialize this gallery", StringComparison.Ordinal);
        var reads = catalog.StateReads.Select(read => read.TourId).ToArray();
        reads.ShouldBe([otherTour, tour, otherTour, tour]);
    }

    [Fact]
    public async Task An_earlier_placement_cannot_show_its_outcome_on_a_return_visit()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var tour = Guid.CreateVersion7();
        var otherTour = Guid.CreateVersion7();
        var started = new TaskCompletionSource<Guid>(TaskCreationOptions.RunContinuationsAsynchronously);
        var response = new TaskCompletionSource<HttpOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        catalog.ServeGalleryOf(Guid.CreateVersion7());
        catalog.PlacementHandler = id =>
        {
            started.TrySetResult(id);
            return response.Task;
        };
        var cut = this.RenderGalleryEditor(tour);
        await cut.Find("button[aria-label='Remove Gallery photo']").ClickAsync();
        var save = cut.SaveButton();

        // Act
        var pending = save.ClickAsync();
        await FakeGalleryEditorApiClient.ReleaseAfter(async () =>
        {
            var requestedTour = await started.Task.WaitAsync(ct);
            requestedTour.ShouldBe(tour);
            await cut.ShowTour(otherTour);
            await cut.ShowTour(tour);
        }, () => response.TrySetResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.Accepted, new Uri("?placementSequence=7", UriKind.Relative))));
        await pending;

        // Assert
        var reads = catalog.StateReads.ToArray();
        reads.ShouldBe([(tour, null), (otherTour, null), (tour, null)]);
        cut.Markup.ShouldNotContain("The gallery change was accepted.", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Earlier_photo_choices_cannot_replace_the_return_visit_selection()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var tour = Guid.CreateVersion7();
        var otherTour = Guid.CreateVersion7();
        var stalePhoto = Guid.CreateVersion7();
        var currentPhoto = Guid.CreateVersion7();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var response = new TaskCompletionSource<HttpOutcome<CatalogGalleryPhotoOptionsDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var visits = 0;
        catalog.StateHandler = id => Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, id != tour
            ? FakeGalleryEditorApiClient.EmptyState
            : FakeGalleryEditorApiClient.EmptyState with
            {
                PhotoIds = [++visits == 1 ? stalePhoto : currentPhoto]
            }));
        catalog.PhotoHandler = async request =>
        {
            if (request.IncludedPhotoIds?.Contains(stalePhoto) == true)
            {
                started.TrySetResult();
                return await response.Task;
            }

            return await FakeGalleryEditorApiClient.CreatePhotoPage(request);
        };
        var cut = this.RenderGalleryEditor(otherTour);

        // Act
        var pending = cut.ShowTour(tour);
        await FakeGalleryEditorApiClient.ReleaseAfter(async () =>
        {
            await started.Task.WaitAsync(ct);
            await cut.ShowTour(otherTour);
            await cut.ShowTour(tour);
        }, () => response.TrySetResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK,
            new CatalogGalleryPhotoOptionsDto([new(stalePhoto, "Earlier photo", null, null)], 1))));
        await pending;

        // Assert
        cut.Find("button[aria-label='Remove Gallery photo']").ShouldNotBeNull();
        cut.Markup.ShouldNotContain("Earlier photo", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Current_visit_writes_reload_the_current_editor()
    {
        // Arrange
        var tour = Guid.CreateVersion7();
        catalog.ServeGalleryOf(Guid.CreateVersion7());
        catalog.PlacementHandler = _ => Task.FromResult(HttpOutcomeMapper.Succeeded(
            HttpStatusCode.Accepted, new Uri("?placementSequence=7", UriKind.Relative)));
        var cut = this.RenderGalleryEditor(tour);
        await cut.Find("button[aria-label='Remove Gallery photo']").ClickAsync();

        // Act
        var action = cut.SaveButton();
        await action.ClickAsync();

        // Assert
        var reads = catalog.StateReads.ToArray();
        reads.ShouldBe([(tour, null), (tour, 7L)]);
        var refresh = cut.RefreshButton();
        refresh.HasAttribute("disabled").ShouldBeFalse();
    }

    [Fact]
    public async Task A_stale_placement_cannot_be_resubmitted_before_loading_the_current_gallery()
    {
        // Arrange
        var tour = Guid.CreateVersion7();
        var originalPhoto = Guid.CreateVersion7();
        var committedPhoto = Guid.CreateVersion7();
        var original = FakeGalleryEditorApiClient.EmptyState with
        {
            PhotoIds = [originalPhoto]
        };
        var current = original with
        {
            StreamVersion = 5,
            ProjectedStreamVersion = 5,
            AcceptedPlacementSequence = 1,
            ResolvedPlacementSequence = 1,
            PhotoIds = [committedPhoto]
        };
        catalog.StateHandler = _ => Task.FromResult(HttpOutcomeMapper.Succeeded(
            HttpStatusCode.OK, catalog.StateReads.Count == 1 ? original : current));
        catalog.PhotoHandler = request =>
        {
            var photos = (request.IncludedPhotoIds ?? []).Select(id => new CatalogGalleryPhotoOptionDto(
                id, id == originalPhoto ? "Original photo" : "Committed photo", null, null)).ToArray();
            return Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new CatalogGalleryPhotoOptionsDto(photos, photos.Length)));
        };
        catalog.PlacementHandler = _ => Task.FromResult(catalog.PlacementRequests.Count == 1
            ? HttpOutcomeMapper.Status(HttpOutcomeKind.Conflict, HttpStatusCode.Conflict)
            : HttpOutcomeMapper.Succeeded(HttpStatusCode.Accepted, new Uri("?placementSequence=2", UriKind.Relative)));
        var cut = this.RenderGalleryEditor(tour);
        await cut.Find("button[aria-label='Remove Original photo']").ClickAsync();

        // Act
        var save = cut.SaveButton();
        await save.ClickAsync();

        // Assert
        cut.Find("[role='alert']").TextContent.ShouldContain("Refresh before trying again.", StringComparison.Ordinal);
        var staleSave = cut.SaveButton();
        var staleEditor = staleSave.Closest("fieldset").ShouldNotBeNull();
        staleEditor.HasAttribute("disabled").ShouldBeTrue();
        var firstWrite = catalog.PlacementRequests.ShouldHaveSingleItem();
        firstWrite.StreamVersion.ShouldBe(3L);
        firstWrite.AcceptedPlacementSequence.ShouldBe(0L);

        // Act
        await staleSave.TriggerEventAsync("onclick", new MouseEventArgs());

        // Assert
        catalog.PlacementRequests.ShouldHaveSingleItem();

        // Act
        var refresh = cut.RefreshButton();
        await refresh.ClickAsync();

        // Assert
        cut.Find("[aria-label='Remove Committed photo']").ShouldNotBeNull();
        cut.FindAll("[role='alert']").ShouldBeEmpty();
        var unchangedSave = cut.SaveButton();
        unchangedSave.HasAttribute("disabled").ShouldBeTrue();

        // Act
        await cut.Find("button[aria-label='Remove Committed photo']").ClickAsync();
        var refreshedSave = cut.SaveButton();
        await refreshedSave.ClickAsync();

        // Assert
        catalog.PlacementRequests.Count.ShouldBe(2);
        var secondWrite = catalog.PlacementRequests[1];
        secondWrite.StreamVersion.ShouldBe(5L);
        secondWrite.AcceptedPlacementSequence.ShouldBe(1L);
    }

    [Fact]
    public async Task A_rejected_selection_can_be_corrected_without_refreshing_the_gallery()
    {
        // Arrange
        var tour = Guid.CreateVersion7();
        catalog.ServeGalleryOf(Guid.CreateVersion7());
        catalog.PlacementHandler = _ => Task.FromResult(HttpOutcomeMapper.Status(HttpOutcomeKind.ValidationProblem, HttpStatusCode.BadRequest));
        var cut = this.RenderGalleryEditor(tour);
        await cut.Find("button[aria-label='Remove Gallery photo']").ClickAsync();

        // Act
        var save = cut.SaveButton();
        await save.ClickAsync();

        // Assert
        var rejectedEditor = cut.Find("fieldset");
        rejectedEditor.HasAttribute("disabled").ShouldBeFalse();
        cut.Find("[role='alert']").TextContent.ShouldContain("Check your selected photos", StringComparison.Ordinal);
        catalog.StateReads.ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("https://catalog.example/gallery-editor?placementSequence=7")]
    [InlineData("/catalog/tours/gallery-editor")]
    [InlineData("?placementSequence=invalid")]
    [InlineData("?placementSequence=0")]
    public async Task An_accepted_change_without_a_local_sequence_waits_for_the_gallery_state(string? location)
    {
        // Arrange
        var tour = Guid.CreateVersion7();
        catalog.ServeGalleryOf(Guid.CreateVersion7());
        catalog.PlacementHandler = _ => Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.Accepted,
            location is null ? null : new Uri(location, UriKind.RelativeOrAbsolute)));
        var cut = this.RenderGalleryEditor(tour);
        await cut.Find("button[aria-label='Remove Gallery photo']").ClickAsync();
        var save = cut.SaveButton();

        // Act
        await save.ClickAsync();

        // Assert
        catalog.StateReads.ShouldBe([(tour, null), (tour, null)]);
        cut.Find("[role='status']").TextContent.ShouldBe("The gallery change was accepted. Refresh to check its status.");
        cut.FindAll("fieldset").ShouldBeEmpty();
    }

    [Theory]
    [InlineData(CatalogGalleryPlacementStatusDto.Applied, "The gallery change was applied.")]
    [InlineData(CatalogGalleryPlacementStatusDto.RejectedAfterPublication, "Publication prevented the queued change from being applied.")]
    [InlineData(CatalogGalleryPlacementStatusDto.ClosedByRetirement, "The tour was retired before the queued change was applied.")]
    public void The_editor_explains_why_an_accepted_placement_resolved(CatalogGalleryPlacementStatusDto status, string message)
    {
        // Arrange
        var editable = status == CatalogGalleryPlacementStatusDto.Applied;
        catalog.Serve(FakeGalleryEditorApiClient.EmptyState with
        {
            PhotoIds = [],
            AcceptedPlacementSequence = 7,
            ResolvedPlacementSequence = 7,
            CanEditGallery = editable,
            IsRetired = status == CatalogGalleryPlacementStatusDto.ClosedByRetirement,
            Outcome = new CatalogGalleryPlacementOutcomeDto(Guid.CreateVersion7(), 7, status)
        });
        var tour = Guid.CreateVersion7();

        // Act
        var cut = this.RenderGalleryEditor(tour);

        // Assert
        cut.Find("[role='status']").TextContent.ShouldBe(message);
        var hasSaveAction = cut.FindAll("button").Any(button => button.TextContent.Trim() == "Save gallery");
        hasSaveAction.ShouldBe(editable);
    }

    [Fact]
    public async Task Removing_the_current_cover_queues_the_remaining_album_without_a_cover()
    {
        // Arrange
        var tour = Guid.CreateVersion7();
        var cover = Guid.CreateVersion7();
        var remainingPhoto = Guid.CreateVersion7();
        catalog.Serve(FakeGalleryEditorApiClient.EmptyState with
        {
            PhotoIds = [cover, remainingPhoto],
            CoverId = cover
        });
        catalog.PhotoHandler = request =>
        {
            var photos = (request.IncludedPhotoIds ?? []).Select(id => new CatalogGalleryPhotoOptionDto(
                id, id == cover ? "Current cover" : "Remaining photo", null, null)).ToArray();
            return Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new CatalogGalleryPhotoOptionsDto(photos, photos.Length)));
        };
        var cut = this.RenderGalleryEditor(tour);

        // Act
        await cut.Find("button[aria-label='Remove Current cover']").ClickAsync();
        var save = cut.SaveButton();
        await save.ClickAsync();

        // Assert
        catalog.ShouldHaveQueuedWithoutCover(remainingPhoto);
    }

    [Fact]
    public async Task Refresh_recovers_the_selected_photos_after_the_initial_lookup_fails()
    {
        // Arrange
        var tour = Guid.CreateVersion7();
        catalog.ServeGalleryOf(Guid.CreateVersion7());
        var attempts = 0;
        catalog.PhotoHandler = request => ++attempts == 1
            ? Task.FromResult(new HttpOutcome<CatalogGalleryPhotoOptionsDto> { Kind = HttpOutcomeKind.TransportFailure })
            : FakeGalleryEditorApiClient.CreatePhotoPage(request);
        var cut = this.RenderGalleryEditor(tour);
        var initialAlert = cut.Find("[role='alert']").TextContent;
        var hadPickerWhileUnavailable = cut.FindAll("#gallery-photos").Count != 0;

        // Act
        var refresh = cut.RefreshButton();
        await refresh.ClickAsync();

        // Assert
        initialAlert.ShouldContain("The selected photos could not be loaded.", StringComparison.Ordinal);
        hadPickerWhileUnavailable.ShouldBeFalse();
        cut.FindAll("[role='alert']").ShouldBeEmpty();
        cut.Find("button[aria-label='Remove Gallery photo']").ShouldNotBeNull();
        catalog.PlacementRequests.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Picker_lookup_errors_are_visible_only_on_the_requesting_visit(bool changeVisit)
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var tour = Guid.CreateVersion7();
        var otherTour = Guid.CreateVersion7();
        var deferredPhoto = Guid.CreateVersion7();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var response = new TaskCompletionSource<HttpOutcome<CatalogGalleryPhotoOptionsDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        catalog.ServeGalleryOf(Guid.CreateVersion7());
        catalog.PhotoHandler = async request =>
        {
            if (request.IncludedPhotoIds?.Contains(deferredPhoto) == true)
            {
                started.TrySetResult();
                return await response.Task;
            }

            return await FakeGalleryEditorApiClient.CreatePhotoPage(request);
        };
        var cut = this.RenderGalleryEditor(tour);
        var picker = cut.FindComponents<ImagePicker<Guid, CatalogGalleryPhotoOptionDto>>()
            .ShouldHaveSingleItem(component => component.Instance.Id == "gallery-photos");
        var lookup = picker.Instance.Lookup.ShouldNotBeNull();

        // Act
        var pending = cut.InvokeAsync(() => lookup([deferredPhoto], ct));
        await FakeGalleryEditorApiClient.ReleaseAfter(async () =>
        {
            await started.Task.WaitAsync(ct);
            if (changeVisit)
            {
                await cut.ShowTour(otherTour);
                await cut.ShowTour(tour);
            }
        }, () => response.TrySetResult(new HttpOutcome<CatalogGalleryPhotoOptionsDto> { Kind = HttpOutcomeKind.NotFound }));
        await pending;
        await cut.ShowTour(tour);

        // Assert
        cut.FindAll("[role='alert']").Count.ShouldBe(changeVisit ? 0 : 1);
    }
}
