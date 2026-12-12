using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Domain;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

/// <summary>Verifies the gallery editor tokens and placement outcomes read through the Catalog tour authoring service.</summary>
[Trait(TestTraitNames.AreaName, TestAreas.Catalog)]
public sealed class CatalogTourGalleryEditorStateTests
{
    [Fact]
    public async Task A_requested_placement_sequence_must_be_positive()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        Func<Task> read = async () => _ = await scenario.Service.GetGalleryEditorState(tour.CatalogTourId, 0, canPublish: true, ct);

        // Act
        var refused = await read.ShouldThrow<ArgumentOutOfRangeException>();

        // Assert
        refused.ParamName.ShouldBe("placementSequence");
    }

    [Fact]
    public async Task The_editor_state_of_an_unknown_tour_is_not_found()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();

        // Act
        var result = await scenario.Service.GetGalleryEditorState(Guid.CreateVersion7(), null, canPublish: true, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("The Catalog tour was not found.");
    }

    [Fact]
    public async Task A_tour_without_placements_reports_its_tokens_and_no_outcome()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);

        // Act
        var result = await scenario.Service.GetGalleryEditorState(tour.CatalogTourId, null, canPublish: false, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Ok);
        var state = result.Value;
        state.StreamVersion.ShouldBe(1);
        state.ProjectedStreamVersion.ShouldBe(1);
        state.AcceptedPlacementSequence.ShouldBe(0);
        state.ResolvedPlacementSequence.ShouldBe(0);
        state.PhotoIds.ShouldBeEmpty();
        state.CoverId.ShouldBeNull();
        state.IsRetired.ShouldBeFalse();
        state.CanEditGallery.ShouldBeTrue();
        state.MaximumPhotoCount.ShouldBe(CatalogDomainLimits.MaxGalleryPhotos);
        state.Outcome.ShouldBeNull();
    }

    [Fact]
    public async Task A_placement_sequence_that_was_never_accepted_is_not_found()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);

        // Act
        var result = await scenario.Service.GetGalleryEditorState(tour.CatalogTourId, 2, canPublish: true, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("The Catalog placement was not found.");
    }

    [Fact]
    public async Task An_accepted_placement_is_pending_until_it_is_applied()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var photo = await scenario.AddPhoto(tour.CatalogTourId, 0, isCover: false, ct);
        var queued = await scenario.Service.QueueGallery(tour.CatalogTourId, [photo], photo, 1, 0, canPublish: true, ct);
        var intent = await scenario.Intents.GetIntent(tour.CatalogTourId, 1, ct);

        // Act
        var pending = await scenario.Service.GetGalleryEditorState(tour.CatalogTourId, null, canPublish: true, ct);
        await scenario.Service.ApplyGalleryIntents(tour.CatalogTourId, 1, ct);
        var applied = await scenario.Service.GetGalleryEditorState(tour.CatalogTourId, 1, canPublish: true, ct);

        // Assert
        queued.Status.ShouldBe(ResultStatus.Ok);
        var intentId = intent.ShouldNotBeNull().Id;
        pending.Value.Outcome.ShouldBe(new CatalogGalleryPlacementOutcomeDto(intentId, 1, CatalogGalleryPlacementStatusDto.Pending));
        pending.Value.AcceptedPlacementSequence.ShouldBe(1);
        pending.Value.ResolvedPlacementSequence.ShouldBe(0);
        pending.Value.PhotoIds.ShouldBeEmpty();
        applied.Value.Outcome.ShouldBe(new CatalogGalleryPlacementOutcomeDto(intentId, 1, CatalogGalleryPlacementStatusDto.Applied));
        applied.Value.ResolvedPlacementSequence.ShouldBe(1);
        applied.Value.StreamVersion.ShouldBe(2);
        applied.Value.ProjectedStreamVersion.ShouldBe(2);
        applied.Value.PhotoIds.ShouldNotBeNull().ShouldBe([photo]);
        applied.Value.CoverId.ShouldBe(photo);
    }

    [Fact]
    public async Task A_placement_accepted_without_publish_permission_is_rejected_once_the_tour_is_published()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var photo = await scenario.AddPhoto(tour.CatalogTourId, 0, isCover: false, ct);
        var queued = await scenario.Service.QueueGallery(tour.CatalogTourId, [photo], null, 1, 0, canPublish: false, ct);
        var presentation = new Application.Tours.CatalogTourPresentationUpdate("Andes 2026", "andes-2026", "Ride the Andes.", "", "", "", "");
        var edited = await scenario.Service.UpdatePresentation(tour.CatalogTourId, presentation, 1, ct);
        var published = await scenario.Service.Publish(tour.CatalogTourId, 2, ct);
        await scenario.Service.ApplyGalleryIntents(tour.CatalogTourId, 1, ct);

        // Act
        var result = await scenario.Service.GetGalleryEditorState(tour.CatalogTourId, null, canPublish: false, ct);

        // Assert
        queued.Status.ShouldBe(ResultStatus.Ok);
        edited.Status.ShouldBe(ResultStatus.Ok);
        published.Status.ShouldBe(ResultStatus.Ok);
        result.Status.ShouldBe(ResultStatus.Ok);
        result.Value.Outcome.ShouldNotBeNull().Status.ShouldBe(CatalogGalleryPlacementStatusDto.RejectedAfterPublication);
        result.Value.ResolvedPlacementSequence.ShouldBe(1);
        result.Value.StreamVersion.ShouldBe(4);
        result.Value.ProjectedStreamVersion.ShouldBe(4);
        result.Value.PhotoIds.ShouldBeEmpty();
        result.Value.CanEditGallery.ShouldBeFalse();
    }

    [Fact]
    public async Task A_placement_left_unapplied_by_a_retired_tour_is_closed_by_the_retirement()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var photo = await scenario.AddPhoto(tour.CatalogTourId, 0, isCover: false, ct);
        var queued = await scenario.Service.QueueGallery(tour.CatalogTourId, [photo], null, 1, 0, canPublish: true, ct);
        await scenario.Retire(tour, ct);

        // Act
        var result = await scenario.Service.GetGalleryEditorState(tour.CatalogTourId, null, canPublish: true, ct);

        // Assert
        queued.Status.ShouldBe(ResultStatus.Ok);
        result.Status.ShouldBe(ResultStatus.Ok);
        result.Value.Outcome.ShouldNotBeNull().Status.ShouldBe(CatalogGalleryPlacementStatusDto.ClosedByRetirement);
        result.Value.IsRetired.ShouldBeTrue();
        result.Value.CanEditGallery.ShouldBeFalse();
        result.Value.ResolvedPlacementSequence.ShouldBe(0);
    }
}
