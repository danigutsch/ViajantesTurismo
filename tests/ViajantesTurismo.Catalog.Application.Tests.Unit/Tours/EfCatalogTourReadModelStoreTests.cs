using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Infrastructure.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

public sealed class EfCatalogTourReadModelStoreTests
{
    [Fact]
    [Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
    public async Task Tour_reload_observes_public_visibility_committed_while_waiting_for_a_lease()
    {
        // Arrange
        var database = Guid.CreateVersion7().ToString("N");
        var root = new InMemoryDatabaseRoot();
        await using var firstContext = CatalogDbContextTestFactory.Create(database, root);
        await using var secondContext = CatalogDbContextTestFactory.Create(database, root);
        var firstStore = new EfCatalogTourReadModelStore(firstContext);
        var secondStore = new EfCatalogTourReadModelStore(secondContext);
        var tour = EfCatalogTourReadModelStoreTestsHelpers.CreateTour(Guid.CreateVersion7(), "Tour") with
        {
            Summary = "Ready for public delivery"
        };
        await firstStore.UpsertDraft(tour, TestContext.Current.CancellationToken);
        var beforeWait = await firstStore.GetTour(tour.CatalogTourId, TestContext.Current.CancellationToken);
        beforeWait.ShouldNotBeNull();
        _ = await secondStore.SetPublicationStatus(tour.CatalogTourId, true, 2, 2, TimeProvider.System.GetUtcNow(), TestContext.Current.CancellationToken);

        // Act
        var afterWait = await firstStore.GetTour(tour.CatalogTourId, TestContext.Current.CancellationToken);

        // Assert
        afterWait.ShouldNotBeNull();
        afterWait.IsPubliclyVisible.ShouldBeTrue();
        afterWait.StreamVersion.ShouldBe(2);
    }

    [Fact]
    public async Task ListTours_returns_stable_title_ordering()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = EfTourReadModelScenario.Empty();
        await scenario.HasDraft(Guid.CreateVersion7(), "Zulu", ct);
        await scenario.HasDraft(Guid.CreateVersion7(), "Bravo", ct);
        await scenario.HasDraft(Guid.CreateVersion7(), "Alpha", ct);

        // Act
        var tours = await scenario.Store.ListTours(ct);

        // Assert
        tours.ShouldMatchCollection(tour => tour.Title.ShouldBe("Alpha"), tour => tour.Title.ShouldBe("Bravo"), tour => tour.Title.ShouldBe("Zulu"));
    }

    [Fact]
    public async Task GetTour_returns_matching_tour()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = EfTourReadModelScenario.Empty();
        var tourId = Guid.CreateVersion7();
        await scenario.HasDraft(tourId, "Draft", ct);

        // Act
        var tour = await scenario.Store.GetTour(tourId, ct);

        // Assert
        _ = tour.ShouldNotBeNull();
        tour.CatalogTourId.ShouldBe(tourId);
        tour.Title.ShouldBe("Draft");
    }

    [Fact]
    public async Task GetTour_returns_null_when_tour_is_missing()
    {
        // Arrange
        await using var scenario = EfTourReadModelScenario.Empty();

        // Act
        var tour = await scenario.Store.GetTour(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        tour.ShouldBeNull();
    }

    [Fact]
    public async Task Presentation_and_publication_status_round_trip_public_fields()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = EfTourReadModelScenario.Empty();
        var tourId = Guid.CreateVersion7();
        await scenario.HasDraft(tourId, "Draft", ct);
        var presentation = new CatalogTourPresentationUpdate(
            "Published Tour",
            "published-tour",
            "Tour summary",
            "First paragraph.\n\nSecond paragraph.",
            "Day one: ride.\nDay two: rest.",
            "Published Tour SEO",
            "Published tour search description.");

        // Act
        var updated = await scenario.Edit(tourId, presentation, streamVersion: 2, ct);
        _ = await scenario.SetPublished(tourId, isPublished: true, streamVersion: 3, ct);
        var published = await scenario.Store.GetPublishedTourBySlug("published-tour", ct);

        // Assert
        _ = updated.ShouldNotBeNull();
        updated.Title.ShouldBe("Published Tour");
        updated.Slug.ShouldBe("published-tour");
        updated.Summary.ShouldBe("Tour summary");
        updated.Description.ShouldBe("First paragraph.\n\nSecond paragraph.");
        updated.Itinerary.ShouldBe("Day one: ride.\nDay two: rest.");
        updated.SeoTitle.ShouldBe("Published Tour SEO");
        updated.SeoDescription.ShouldBe("Published tour search description.");
        updated.IsPublished.ShouldBeFalse();
        _ = published.ShouldNotBeNull();
        published.CatalogTourId.ShouldBe(tourId);
        published.StreamVersion.ShouldBe(3);
    }

    [Fact]
    public async Task Published_row_is_public_without_summary_or_stream_history()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = EfTourReadModelScenario.Empty();
        var tourId = Guid.CreateVersion7();
        var tour = EfCatalogTourReadModelStoreTestsHelpers.CreateTour(
            tourId,
            "Published Tour",
            "published-tour",
            isPublished: true) with
        {
            StreamVersion = 1,
            Summary = string.Empty
        };
        await scenario.HasDraft(tour, ct);

        // Act
        var stored = await scenario.Store.GetTour(tourId, ct);
        var published = await scenario.Store.GetPublishedTourBySlug(tour.Slug, ct);

        // Assert
        stored.ShouldNotBeNull().IsPublished.ShouldBeTrue();
        published.ShouldNotBeNull().CatalogTourId.ShouldBe(tourId);
    }

    [Fact]
    public async Task Out_of_order_partial_projections_preserve_presentation_and_publication_fields()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = EfTourReadModelScenario.Empty();
        var tourId = Guid.CreateVersion7();
        await scenario.HasDraft(tourId, "Draft", "draft-tour", isPublished: false, ct);
        _ = await scenario.SetPublished(tourId, isPublished: true, streamVersion: 3, ct);

        // Act
        _ = await scenario.Edit(
            tourId,
            new CatalogTourPresentationUpdate("Published Tour", "published-tour", "Tour summary", "", "", "", ""),
            streamVersion: 2,
            ct);
        var projected = await scenario.Store.GetTour(tourId, ct);

        // Assert
        projected.ShouldNotBeNull();
        projected.Title.ShouldBe("Published Tour");
        projected.Summary.ShouldBe("Tour summary");
        projected.IsPublished.ShouldBeTrue();
        projected.StreamVersion.ShouldBe(3);
        projected.Position.ShouldBe(3);
    }

    [Fact]
    public async Task Presentation_after_an_unprojected_unpublish_clears_stale_publication()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = EfTourReadModelScenario.Empty();
        var tourId = Guid.CreateVersion7();
        await scenario.HasDraft(tourId, "Draft", "draft-tour", isPublished: false, ct);
        _ = await scenario.Edit(
            tourId,
            new CatalogTourPresentationUpdate("Published Tour", "published-tour", "Tour summary", "", "", "", ""),
            streamVersion: 2,
            ct);
        _ = await scenario.SetPublished(tourId, isPublished: true, streamVersion: 3, ct);

        // Act
        var projected = await scenario.Edit(
            tourId,
            new CatalogTourPresentationUpdate("Edited Draft", "edited-draft", "Edited summary", "", "", "", ""),
            streamVersion: 5,
            ct);
        var publicTour = await scenario.Store.GetPublishedTourBySlug("edited-draft", ct);

        // Assert
        projected.ShouldNotBeNull();
        projected.IsPublished.ShouldBeFalse();
        projected.StreamVersion.ShouldBe(5);
        projected.Position.ShouldBe(5);
        publicTour.ShouldBeNull();
    }

    [Fact]
    public async Task Delayed_publish_before_a_newer_presentation_does_not_restore_stale_publication()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = EfTourReadModelScenario.Empty();
        var tourId = Guid.CreateVersion7();
        await scenario.HasDraft(tourId, "Draft", "draft-tour", isPublished: false, ct);
        _ = await scenario.Edit(
            tourId,
            new CatalogTourPresentationUpdate("Edited Draft", "edited-draft", "Edited summary", "", "", "", ""),
            streamVersion: 5,
            ct);

        // Act
        var projected = await scenario.SetPublished(tourId, isPublished: true, streamVersion: 3, ct);
        var publicTour = await scenario.Store.GetPublishedTourBySlug("edited-draft", ct);

        // Assert
        projected.ShouldNotBeNull();
        projected.IsPublished.ShouldBeFalse();
        projected.StreamVersion.ShouldBe(5);
        projected.Position.ShouldBe(5);
        publicTour.ShouldBeNull();
    }

    [Fact]
    public async Task UpdatePresentation_trims_title_and_slug()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = EfTourReadModelScenario.Empty();
        var tourId = Guid.CreateVersion7();
        await scenario.HasDraft(tourId, "Draft", ct);

        // Act
        var updated = await scenario.Edit(
            tourId,
            new CatalogTourPresentationUpdate("  Public Title  ", "  Mixed-Case-Slug  ", "", "", "", "", ""),
            streamVersion: 2,
            ct);

        // Assert
        _ = updated.ShouldNotBeNull();
        updated.Title.ShouldBe("Public Title");
        updated.Slug.ShouldBe("Mixed-Case-Slug");
    }

    [Fact]
    public async Task Presentation_watermark_prevents_an_older_projection_from_overwriting_a_newer_one()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var race = await EfTourReadModelRaceScenario.Seeded(
            stored =>
            {
                stored.Position = 5;
                stored.PublicationPosition = 5;
            },
            ct);
        race.Newer.Title = "Newer projection";
        race.Newer.PresentationPosition = 3;
        race.Older.Title = "Older projection";
        race.Older.PresentationPosition = 2;
        await race.SaveNewer(ct);

        // Act
        Func<Task> saveOlderProjection = () => race.SaveOlder(ct);

        // Assert
        await saveOlderProjection.ShouldThrow<DbUpdateConcurrencyException>();
        var persisted = await race.ReadStored(ct);
        persisted.Title.ShouldBe("Newer projection");
        persisted.PresentationPosition.ShouldBe(3);
        persisted.Position.ShouldBe(5);
    }

    [Fact]
    public async Task Publication_watermark_prevents_an_older_projection_from_overwriting_a_newer_one()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var race = await EfTourReadModelRaceScenario.Seeded(
            stored =>
            {
                stored.Position = 5;
                stored.PresentationPosition = 5;
            },
            ct);
        race.Newer.IsPublished = true;
        race.Newer.PublicationPosition = 3;
        race.Older.IsPublished = false;
        race.Older.PublicationPosition = 2;
        await race.SaveNewer(ct);

        // Act
        Func<Task> saveOlderProjection = () => race.SaveOlder(ct);

        // Assert
        await saveOlderProjection.ShouldThrow<DbUpdateConcurrencyException>();
        var persisted = await race.ReadStored(ct);
        persisted.IsPublished.ShouldBeTrue();
        persisted.PublicationPosition.ShouldBe(3);
        persisted.Position.ShouldBe(5);
    }

    [Fact]
    public async Task UpdatePresentation_returns_null_when_tour_is_missing()
    {
        // Arrange
        await using var scenario = EfTourReadModelScenario.Empty();

        // Act
        var updated = await scenario.Edit(
            Guid.CreateVersion7(),
            new CatalogTourPresentationUpdate("Public Title", "public-title", "", "", "", "", ""),
            streamVersion: 2,
            TestContext.Current.CancellationToken);

        // Assert
        updated.ShouldBeNull();
    }

    [Fact]
    public async Task UpsertDraft_trims_slug_for_new_rows()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = EfTourReadModelScenario.Empty();
        var tourId = Guid.CreateVersion7();

        // Act
        await scenario.HasDraft(tourId, "Draft", " mixed-slug ", isPublished: true, ct);
        var tour = await scenario.Store.GetTour(tourId, ct);

        // Assert
        _ = tour.ShouldNotBeNull();
        tour.Slug.ShouldBe("mixed-slug");
    }

    [Fact]
    public async Task GetPublishedTourBySlug_trims_lookup_slug()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = EfTourReadModelScenario.Empty();
        var tourId = Guid.CreateVersion7();
        await scenario.HasDraft(
            EfCatalogTourReadModelStoreTestsHelpers.CreateTour(tourId, "Draft", "mixed-slug", isPublished: true) with
            {
                Summary = "Tour summary",
                StreamVersion = 3
            },
            ct);

        // Act
        var tour = await scenario.Store.GetPublishedTourBySlug(" mixed-slug ", ct);

        // Assert
        _ = tour.ShouldNotBeNull();
        tour.CatalogTourId.ShouldBe(tourId);
    }

    [Fact]
    public async Task GetPublishedTourBySlug_uses_exact_slug_casing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = EfTourReadModelScenario.Empty();
        await scenario.HasDraft(Guid.CreateVersion7(), "Draft", "Mixed-Slug", isPublished: true, ct);

        // Act
        var tour = await scenario.Store.GetPublishedTourBySlug("mixed-slug", ct);

        // Assert
        tour.ShouldBeNull();
    }

    [Fact]
    public async Task GetPublishedTourBySlug_returns_null_when_tour_is_unpublished()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = EfTourReadModelScenario.Empty();
        await scenario.HasDraft(Guid.CreateVersion7(), "Draft", "DRAFT", isPublished: false, ct);

        // Act
        var tour = await scenario.Store.GetPublishedTourBySlug("draft", ct);

        // Assert
        tour.ShouldBeNull();
    }

    [Fact]
    public async Task UpsertDraft_preserves_existing_presentation_fields()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = EfTourReadModelScenario.Empty();
        var tourId = Guid.CreateVersion7();
        await scenario.HasDraft(tourId, "Draft", ct);
        await scenario.Edit(
            tourId,
            new CatalogTourPresentationUpdate(
                "Public Title",
                "public-title",
                "Tour summary",
                "Tour description",
                "Tour itinerary",
                "Tour SEO title",
                "Tour SEO description"),
            streamVersion: 2,
            ct);
        _ = await scenario.SetPublished(tourId, isPublished: true, streamVersion: 3, ct);

        // Act
        await scenario.HasDraft(tourId, "Projection Title", ct);
        var tours = await scenario.Store.ListTours(ct);

        // Assert
        var tour = tours.ShouldHaveSingleItem();
        tour.Title.ShouldBe("Public Title");
        tour.Slug.ShouldBe("public-title");
        tour.Summary.ShouldBe("Tour summary");
        tour.Description.ShouldBe("Tour description");
        tour.Itinerary.ShouldBe("Tour itinerary");
        tour.SeoTitle.ShouldBe("Tour SEO title");
        tour.SeoDescription.ShouldBe("Tour SEO description");
        tour.IsPublished.ShouldBeTrue();
    }
}
