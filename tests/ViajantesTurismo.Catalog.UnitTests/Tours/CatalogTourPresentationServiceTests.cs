using SharedKernel.EventSourcing;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Domain.Tours;

namespace ViajantesTurismo.Catalog.UnitTests.Tours;

/// <summary>Verifies presentation edits and publication transitions made through the Catalog tour authoring service.</summary>
[Trait(TestTraitNames.AreaName, TestAreas.Catalog)]
public sealed class CatalogTourPresentationServiceTests
{
    private static readonly CatalogTourPresentationUpdate Presentation = new(
        "Camino Norte", "camino-norte", "Ride the Camino Norte.", "Description", "Itinerary", "SEO title", "SEO description");

    [Fact]
    public async Task Editing_the_presentation_of_an_unknown_tour_is_not_found()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();

        // Act
        var result = await scenario.Service.UpdatePresentation(Guid.CreateVersion7(), Presentation, 1, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("The Catalog tour was not found.");
        scenario.SlugLock.AcquiredSlugs.ShouldBeEmpty();
    }

    [Fact]
    public async Task Editing_the_presentation_stores_the_change_and_refreshes_the_projection()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);

        // Act
        var result = await scenario.Service.UpdatePresentation(tour.CatalogTourId, Presentation, 1, ct);
        var stream = await scenario.Stream(tour, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Ok);
        result.Value.Title.ShouldBe("Camino Norte");
        result.Value.Slug.ShouldBe("camino-norte");
        result.Value.Summary.ShouldBe("Ride the Camino Norte.");
        result.Value.StreamVersion.ShouldBe(2);
        result.Value.IsPublished.ShouldBeFalse();
        stream.Count.ShouldBe(2);
        var stored = stream[1].Data.ShouldBeOfType<CatalogTourPresentationChanged>();
        stored.CatalogTourId.ShouldBe(tour.CatalogTourId);
        stored.Slug.ShouldBe("camino-norte");
        scenario.SlugLock.AcquiredSlugs.ShouldBe(["camino-norte"]);
    }

    [Fact]
    public async Task Repeating_the_current_presentation_returns_the_projection_without_storing_another_change()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var first = await scenario.Service.UpdatePresentation(tour.CatalogTourId, Presentation, 1, ct);

        // Act
        var repeated = await scenario.Service.UpdatePresentation(tour.CatalogTourId, Presentation, 2, ct);
        var stream = await scenario.Stream(tour, ct);

        // Assert
        first.Status.ShouldBe(ResultStatus.Ok);
        repeated.Status.ShouldBe(ResultStatus.Ok);
        repeated.Value.ShouldBe(first.Value);
        stream.Count.ShouldBe(2);
    }

    [Fact]
    public async Task A_slug_that_another_tour_already_uses_is_refused_without_storing_a_change()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var owner = await scenario.SeedDraft("camino-norte", ct);
        var tour = await scenario.SeedDraft("andes-2026", ct);
        Func<Task> update = async () => _ = await scenario.Service.UpdatePresentation(tour.CatalogTourId, Presentation, 1, ct);

        // Act
        var conflict = await update.ShouldThrow<CatalogTourSlugConflictException>();
        var stream = await scenario.Stream(tour, ct);
        var ownerStream = await scenario.Stream(owner, ct);

        // Assert
        conflict.Message.ShouldBe("The public tour slug is already in use.");
        stream.Count.ShouldBe(1);
        ownerStream.Count.ShouldBe(1);
    }

    [Fact]
    public async Task A_slug_is_taken_by_the_tour_that_changed_to_it_and_the_slug_it_left_becomes_available()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var renamed = await scenario.SeedDraft("andes-2026", ct);
        var tour = await scenario.SeedDraft("patagonia-2026", ct);
        var rename = await scenario.Service.UpdatePresentation(renamed.CatalogTourId, Presentation, 1, ct);
        var released = Presentation with
        {
            Slug = "andes-2026"
        };
        Func<Task> takeCurrent = async () => _ = await scenario.Service.UpdatePresentation(tour.CatalogTourId, Presentation, 1, ct);

        // Act
        var conflict = await takeCurrent.ShouldThrow<CatalogTourSlugConflictException>();
        var result = await scenario.Service.UpdatePresentation(tour.CatalogTourId, released, 1, ct);

        // Assert
        rename.Status.ShouldBe(ResultStatus.Ok);
        conflict.Message.ShouldBe("The public tour slug is already in use.");
        result.Status.ShouldBe(ResultStatus.Ok);
        result.Value.Slug.ShouldBe("andes-2026");
    }

    [Fact]
    public async Task Editing_the_presentation_of_a_published_tour_is_a_conflict()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedPublished("andes-2026", ct);
        var update = Presentation with
        {
            Slug = "andes-2026"
        };

        // Act
        var result = await scenario.Service.UpdatePresentation(tour.CatalogTourId, update, 3, ct);
        var stream = await scenario.Stream(tour, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail
            .ShouldBe("Published tours must be unpublished before their presentation can change.");
        stream.Count.ShouldBe(3);
    }

    [Fact]
    public async Task An_edit_based_on_a_stale_stream_version_is_refused_as_a_revision_conflict()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        Func<Task> update = async () => _ = await scenario.Service.UpdatePresentation(tour.CatalogTourId, Presentation, 4, ct);

        // Act
        var conflict = await update.ShouldThrow<ExpectedStreamRevisionConflictException>();
        var stream = await scenario.Stream(tour, ct);

        // Assert
        conflict.StreamId.ShouldBe(CatalogTourStreamIds.FromAdminTourId(tour.AdminTourId));
        stream.Count.ShouldBe(1);
    }

    [Fact]
    public async Task A_projection_row_that_names_another_tour_than_its_stream_is_refused()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var mismatched = await scenario.SeedProjectionOfAnotherTour(tour, ct);
        Func<Task> publish = async () => _ = await scenario.Service.Publish(mismatched.CatalogTourId, 1, ct);

        // Act
        var refused = await publish.ShouldThrow<InvalidOperationException>();
        var stream = await scenario.Stream(tour, ct);

        // Assert
        refused.Message.ShouldBe("Catalog tour read model and event stream identifiers do not match.");
        stream.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Publishing_an_unknown_tour_is_not_found()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();

        // Act
        var result = await scenario.Service.Publish(Guid.CreateVersion7(), 1, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("The Catalog tour was not found.");
    }

    [Fact]
    public async Task Publishing_a_tour_without_a_summary_is_invalid_and_stores_nothing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);

        // Act
        var result = await scenario.Service.Publish(tour.CatalogTourId, 1, ct);
        var stream = await scenario.Stream(tour, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        var errors = result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull();
        errors["Summary"].ShouldHaveSingleItem().ShouldBe("Catalog tours require a title, summary, and slug before publication.");
        stream.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Publishing_a_ready_tour_stores_the_publication_and_makes_it_publicly_visible()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var edited = await scenario.Service.UpdatePresentation(tour.CatalogTourId, Presentation, 1, ct);

        // Act
        var result = await scenario.Service.Publish(tour.CatalogTourId, 2, ct);
        var stream = await scenario.Stream(tour, ct);

        // Assert
        edited.Status.ShouldBe(ResultStatus.Ok);
        result.Status.ShouldBe(ResultStatus.Ok);
        result.Value.IsPublished.ShouldBeTrue();
        result.Value.IsPubliclyVisible.ShouldBeTrue();
        result.Value.StreamVersion.ShouldBe(3);
        stream.Count.ShouldBe(3);
        stream[2].Data.ShouldBeOfType<CatalogTourPublished>().CatalogTourId.ShouldBe(tour.CatalogTourId);
    }

    [Fact]
    public async Task A_publication_whose_projection_fails_is_committed_and_reported_as_waiting_for_projection()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var edited = await scenario.Service.UpdatePresentation(tour.CatalogTourId, Presentation, 1, ct);
        scenario.ReadModel.FailNextPublicationProjection = true;
        Func<Task> publish = async () => _ = await scenario.Service.Publish(tour.CatalogTourId, 2, ct);

        // Act
        var pending = await publish.ShouldThrow<CatalogTourProjectionPendingException>();
        var stream = await scenario.Stream(tour, ct);
        var projected = await scenario.ReadModel.GetTour(tour.CatalogTourId, ct);

        // Assert
        edited.Status.ShouldBe(ResultStatus.Ok);
        pending.Message.ShouldBe("The Catalog tour change was committed and is waiting for projection.");
        pending.InnerException.ShouldBeOfType<InvalidOperationException>().Message.ShouldBe("Simulated publication projection failure.");
        stream.Count.ShouldBe(3);
        stream[2].Data.ShouldBeOfType<CatalogTourPublished>();
        projected.ShouldNotBeNull().IsPublished.ShouldBeFalse();
    }

    [Fact]
    public async Task Unpublishing_an_unknown_tour_is_not_found()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();

        // Act
        var result = await scenario.Service.Unpublish(Guid.CreateVersion7(), 1, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("The Catalog tour was not found.");
    }

    [Fact]
    public async Task Unpublishing_a_published_tour_stores_the_withdrawal_and_hides_it()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedPublished("andes-2026", ct);

        // Act
        var result = await scenario.Service.Unpublish(tour.CatalogTourId, 3, ct);
        var stream = await scenario.Stream(tour, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Ok);
        result.Value.IsPublished.ShouldBeFalse();
        result.Value.StreamVersion.ShouldBe(4);
        stream.Count.ShouldBe(4);
        stream[3].Data.ShouldBeOfType<CatalogTourUnpublished>().CatalogTourId.ShouldBe(tour.CatalogTourId);
    }

    [Fact]
    public async Task Unpublishing_a_draft_returns_it_unchanged_without_storing_an_event()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);

        // Act
        var result = await scenario.Service.Unpublish(tour.CatalogTourId, 1, ct);
        var stream = await scenario.Stream(tour, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Ok);
        result.Value.ShouldBe(tour);
        stream.Count.ShouldBe(1);
    }
}
