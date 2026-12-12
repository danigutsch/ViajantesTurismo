using Microsoft.EntityFrameworkCore;
using Npgsql;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents.Tours;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Domain.Tours;
using ViajantesTurismo.Catalog.Testing.Infrastructure;
using ViajantesTurismo.HostedTests.Management.Security;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.HostedTests.Catalog.Infrastructure.Tours;

/// <summary>Verifies the Catalog stores at their conflict, retry, and replay boundaries on PostgreSQL.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class CatalogStoreEdgePostgreSqlTests(HostedTestFixture shared)
{
    private const string SkipProjectionUpdates = """
        CREATE FUNCTION public.skip_tour_projection_update() RETURNS trigger LANGUAGE plpgsql AS $skip$
        BEGIN
            RETURN NULL;
        END;
        $skip$;
        CREATE TRIGGER skip_tour_projection_update BEFORE UPDATE ON public."CatalogTourReadModels"
            FOR EACH ROW EXECUTE FUNCTION public.skip_tour_projection_update();
        """;

    [Fact]
    public async Task The_inbox_operations_view_counts_duplicates_and_pages_them_from_the_newest()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var first = new AdminTourCreatedIntegrationEvent(Guid.CreateVersion7(), TimeProvider.System.GetUtcNow(),
            Guid.CreateVersion7(), "ops-atlas", "Atlas");
        var second = new AdminTourCreatedIntegrationEvent(Guid.CreateVersion7(), TimeProvider.System.GetUtcNow(),
            Guid.CreateVersion7(), "ops-alps", "Alps");
        var empty = await scenario.InboxOperations.ReadHealth(ct);
        await scenario.Deliver(first, ct);
        await scenario.Deliver(second, ct);
        scenario.AdvanceToNextDelivery();
        await scenario.Deliver(first, ct);
        scenario.AdvanceToNextDelivery();
        await scenario.Deliver(second, ct);
        var latest = scenario.AdvanceToNextDelivery();
        await scenario.Deliver(second, ct);

        // Act
        var health = await scenario.InboxOperations.ReadHealth(ct);
        var newest = await scenario.InboxOperations.ReadPage(new CatalogInboxDuplicateFilters(Limit: 1), ct);
        var older = await scenario.InboxOperations.ReadPage(
            new CatalogInboxDuplicateFilters(AfterObservedAt: newest.NextObservedAt, AfterEventId: newest.NextEventId, Limit: 1), ct);
        var withoutEventCursor = await scenario.InboxOperations.ReadPage(
            new CatalogInboxDuplicateFilters(AfterObservedAt: newest.NextObservedAt, Limit: 1), ct);

        // Assert
        empty.ConsumerName.ShouldBe(IntegrationEventConsumerNames.Catalog);
        empty.EntriesWithDuplicates.ShouldBe(0);
        empty.LastObservedAt.ShouldBeNull();
        health.ConsumerName.ShouldBe(IntegrationEventConsumerNames.Catalog);
        health.EntriesWithDuplicates.ShouldBe(2);
        health.DuplicateCount.ShouldBe(3);
        health.LastObservedAt.ShouldBe(latest);
        var newestRow = newest.Rows.ShouldHaveSingleItem();
        newestRow.EventId.ShouldBe(second.EventId);
        newestRow.DuplicateCount.ShouldBe(2);
        newest.NextEventId.ShouldBe(second.EventId);
        var olderRow = older.Rows.ShouldHaveSingleItem();
        olderRow.EventId.ShouldBe(first.EventId);
        olderRow.DuplicateCount.ShouldBe(1);
        older.NextEventId.ShouldBeNull();
        older.NextObservedAt.ShouldBeNull();
        var restartedRow = withoutEventCursor.Rows.ShouldHaveSingleItem();
        restartedRow.EventId.ShouldBe(second.EventId);
    }

    [Fact]
    public async Task The_tour_that_took_an_address_is_shown_there_before_the_tour_that_left_it_is_projected()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var holder = await scenario.SeedDraft("andes", "Andes", ct);
        var mover = await scenario.SeedDraft("alps", "Alps", ct);
        var held = await scenario.ReadTour(holder.Id, ct);
        _ = await scenario.Tours.SetPublicationStatus(holder.Id, true, 2, held.Position + 100, held.UpdatedAt, ct);
        var update = new CatalogTourPresentationUpdate("Alps", held.Slug, "", "", "", "", "");

        // Act
        _ = await scenario.Tours.UpdatePresentation(mover.Id, update, 2, held.Position + 200, held.UpdatedAt, ct);
        _ = await scenario.Tours.SetPublicationStatus(mover.Id, true, 3, held.Position + 300, held.UpdatedAt, ct);

        // Assert
        var shown = await scenario.Tours.GetPublishedTourBySlug(held.Slug, ct);
        shown.ShouldNotBeNull().CatalogTourId.ShouldBe(mover.Id);
    }

    [Fact]
    public async Task A_projection_whose_row_never_accepts_the_update_fails_as_stale_after_its_retries()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var tour = await scenario.SeedDraft(ct);
        var current = await scenario.ReadTour(tour.Id, ct);
        var position = current.Position + 100;
        var update = new CatalogTourPresentationUpdate("Andes", current.Slug, "Changed.", "", "", "", "");
        await scenario.Database.Database.ExecuteSqlRawAsync(SkipProjectionUpdates, ct);

        // Act
        Func<Task> present = async () => await scenario.Tours.UpdatePresentation(tour.Id, update, 2, position, current.UpdatedAt, ct);
        Func<Task> publish = async () => await scenario.Tours.SetPublicationStatus(tour.Id, true, 2, position, current.UpdatedAt, ct);
        Func<Task> arrange = async () => await scenario.Tours.UpdateGallery(
            new CatalogTourGalleryChanged(tour.Id, [], null), 2, position, current.UpdatedAt, ct);

        // Assert
        var stalePresentation = await present.ShouldThrow<DbUpdateConcurrencyException>();
        stalePresentation.Message.ShouldContain("presentation projection remained stale after retries", StringComparison.Ordinal);
        var stalePublication = await publish.ShouldThrow<DbUpdateConcurrencyException>();
        stalePublication.Message.ShouldContain("publication projection remained stale after retries", StringComparison.Ordinal);
        var staleGallery = await arrange.ShouldThrow<DbUpdateConcurrencyException>();
        staleGallery.Message.ShouldContain("gallery projection remained stale after retries", StringComparison.Ordinal);
        var kept = await scenario.ReadTour(tour.Id, ct);
        kept.Summary.ShouldBe(current.Summary);
        kept.Position.ShouldBe(current.Position);
    }

    [Fact]
    public async Task Advancing_the_stream_version_reports_whether_the_tour_exists_without_moving_it_backwards()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var tour = await scenario.SeedDraft(ct);
        var current = await scenario.ReadTour(tour.Id, ct);

        // Act
        var advanced = await scenario.Tours.AdvanceStreamVersion(tour.Id, current.StreamVersion + 5, ct);
        var behind = await scenario.Tours.AdvanceStreamVersion(tour.Id, current.StreamVersion, ct);
        var unknown = await scenario.Tours.AdvanceStreamVersion(Guid.CreateVersion7(), current.StreamVersion + 5, ct);

        // Assert
        advanced.ShouldBeTrue();
        behind.ShouldBeTrue();
        unknown.ShouldBeFalse();
        var stored = await scenario.ReadTour(tour.Id, ct);
        stored.StreamVersion.ShouldBe(current.StreamVersion + 5);
    }

    [Fact]
    public async Task Replaying_an_older_draft_keeps_the_newer_projection_position_and_timestamp()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var tour = await scenario.SeedDraft(ct);
        var current = await scenario.ReadTour(tour.Id, ct);
        var older = current with
        {
            Position = 0,
            UpdatedAt = current.UpdatedAt.AddDays(-1),
            StreamVersion = 0
        };
        var newer = current with
        {
            Position = current.Position + 7,
            UpdatedAt = current.UpdatedAt.AddDays(1)
        };

        // Act
        await scenario.Tours.UpsertDraft(older, ct);
        var afterOlder = await scenario.ReadTour(tour.Id, ct);
        await scenario.Tours.UpsertDraft(newer, ct);
        var afterNewer = await scenario.ReadTour(tour.Id, ct);

        // Assert
        afterOlder.Position.ShouldBe(current.Position);
        afterOlder.UpdatedAt.ShouldBe(current.UpdatedAt);
        afterOlder.StreamVersion.ShouldBe(current.StreamVersion);
        afterNewer.Position.ShouldBe(current.Position + 7);
        afterNewer.UpdatedAt.ShouldBe(current.UpdatedAt.AddDays(1));
    }

    [Fact]
    public async Task A_published_draft_with_an_authored_album_is_stored_with_its_album_and_publication_position()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var photo = Guid.CreateVersion7();
        var draft = new CatalogTourDraftReadModel(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "patagonia", "Patagonia", "patagonia", true, 4, TimeProvider.System.GetUtcNow())
        {
            GalleryPosition = 3,
            GalleryPhotoIds = [photo],
            GalleryCoverId = photo
        };

        // Act
        await scenario.Tours.UpsertDraft(draft, ct);
        var republished = await scenario.Tours.SetPublicationStatus(draft.CatalogTourId, false, 1, 4, draft.UpdatedAt, ct);

        // Assert
        var stored = await scenario.ReadTour(draft.CatalogTourId, ct);
        stored.IsPublished.ShouldBeTrue();
        stored.GalleryPhotoIds.ShouldNotBeNull().ShouldBe([photo]);
        stored.GalleryCoverId.ShouldBe(photo);
        republished.ShouldNotBeNull().IsPublished.ShouldBeTrue();
        var bySlug = await scenario.Tours.GetPublishedTourBySlug("patagonia", ct);
        bySlug.ShouldNotBeNull().CatalogTourId.ShouldBe(draft.CatalogTourId);
    }

    [Fact]
    public async Task Withdrawing_a_tour_again_with_the_same_retirement_adds_no_second_marker_or_completion()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var retirement = new CatalogTourRetired(Guid.CreateVersion7(), Guid.CreateVersion7());
        await scenario.Retirements.Withdraw(retirement, ct);
        var outboxAfterFirst = await scenario.CountOutbox(ct);

        // Act
        await scenario.Retirements.Withdraw(retirement, ct);
        Func<Task> withdrawDifferently = async () =>
            await scenario.Retirements.Withdraw(new CatalogTourRetired(retirement.AdminTourId, Guid.CreateVersion7()), ct);

        // Assert
        var outboxAfterReplay = await scenario.CountOutbox(ct);
        outboxAfterReplay.ShouldBe(outboxAfterFirst);
        var markers = await scenario.Database.CatalogTourRetirements.CountAsync(marker => marker.AdminTourId == retirement.AdminTourId, ct);
        markers.ShouldBe(1);
        var mismatch = await withdrawDifferently.ShouldThrow<InvalidOperationException>();
        mismatch.Message.ShouldBe("The Catalog tour already has a different retirement marker.");
    }

    [Fact]
    public async Task A_cancelled_wait_for_an_upload_fingerprint_releases_its_transaction_for_the_next_reservation()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var holder = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        await using var waiter = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        await using var probe = NpgsqlDataSource.Create(database.ConnectionString);
        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(ct);
        const string fingerprint = "sha256:contended-upload";
        var held = await holder.Uploads.Reserve(Guid.CreateVersion7(), fingerprint, ct);

        // Act
        var blocked = waiter.Uploads.Reserve(Guid.CreateVersion7(), fingerprint, waiting.Token).AsTask();
        await PostgreSqlAdvisoryLockProbe.WaitForBlockedLock(probe, TimeSpan.FromSeconds(20), ct);
        await waiting.CancelAsync();
        Func<Task> observe = async () => await blocked;
        var cancellation = await observe.ShouldThrow<OperationCanceledException>();
        await held.DisposeAsync();
        var next = await waiter.Uploads.Reserve(Guid.CreateVersion7(), fingerprint, ct);

        // Assert
        cancellation.CancellationToken.IsCancellationRequested.ShouldBeTrue();
        next.ExistingImage.ShouldBeNull();
        await next.DisposeAsync();
    }

    [Fact]
    public async Task Of_two_uploads_with_one_identifier_the_second_save_is_refused_and_a_later_reservation_finds_the_first()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var first = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        await using var second = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        await using var later = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var tourId = Guid.CreateVersion7();
        var image = PublicMediaImageTestFactory.CreateReadyImage(tourId, "one.jpg", "one-640.jpg", "sha256:one", "One", 0, isCover: true);
        var firstUpload = await first.Uploads.Reserve(image.Id, "sha256:first-upload", ct);
        var secondUpload = await second.Uploads.Reserve(image.Id, "sha256:second-upload", ct);

        // Act
        await firstUpload.Save(image, canPublishGalleryPlacement: null, ct);
        Func<Task> repeat = async () => await secondUpload.Save(image, canPublishGalleryPlacement: null, ct);
        _ = await repeat.ShouldThrow<MediaImageAlreadyStoredException>();
        await firstUpload.DisposeAsync();
        await secondUpload.DisposeAsync();
        var laterUpload = await later.Uploads.Reserve(image.Id, "sha256:third-upload", ct);

        // Assert
        laterUpload.ExistingImage.ShouldNotBeNull().Id.ShouldBe(image.Id);
        await laterUpload.DisposeAsync();
    }

    [Fact]
    public async Task Photo_options_fall_back_to_the_caption_or_identifier_and_shorten_long_labels()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var tour = await scenario.SeedDraft(ct);
        var photos = Enumerable.Range(0, 4).Select(index => PublicMediaImageTestFactory.CreateReadyImage(
            tour.Id, $"label-{index}.jpg", $"label-{index}-640.jpg", $"sha256:label-{index}", $"Photo {index}", index, index == 0)).ToArray();
        scenario.Database.PublicMediaImages.AddRange(photos);
        await scenario.Database.SaveChangesAsync(ct);
        var longText = new string('a', 79) + "\U0001F6B2 and the rest of a long description";
        var captioned = photos[0].Id;
        var unlabelled = photos[1].Id;
        var lengthy = photos[2].Id;
        var split = photos[3].Id;
        await scenario.Database.PublicMediaImages.Where(image => image.Id == captioned).ExecuteUpdateAsync(
            setters => setters.SetProperty(image => image.AltText, " ").SetProperty(image => image.Caption, "Summit caption"), ct);
        await scenario.Database.PublicMediaImages.Where(image => image.Id == unlabelled).ExecuteUpdateAsync(
            setters => setters.SetProperty(image => image.AltText, "").SetProperty(image => image.Caption, (string?)null), ct);
        await scenario.Database.PublicMediaImages.Where(image => image.Id == lengthy).ExecuteUpdateAsync(
            setters => setters.SetProperty(image => image.AltText, new string('b', 81)), ct);
        await scenario.Database.PublicMediaImages.Where(image => image.Id == split).ExecuteUpdateAsync(
            setters => setters.SetProperty(image => image.AltText, longText), ct);

        // Act
        var options = await scenario.SearchPhotoOptions(tour.Id, null, ct);
        var byIdentifier = await scenario.SearchPhotoOptions(tour.Id, unlabelled.ToString("D"), ct);

        // Assert
        var labels = options.Items.ToDictionary(option => option.Id, option => option.Label);
        labels[captioned].ShouldBe("Summit caption");
        labels[unlabelled].ShouldBe($"Photo {unlabelled:D}");
        labels[lengthy].ShouldBe(new string('b', 80) + "…");
        labels[split].ShouldBe(new string('a', 79) + "…");
        var found = byIdentifier.Items.ShouldHaveSingleItem();
        found.Id.ShouldBe(unlabelled);
    }
}
