using Microsoft.EntityFrameworkCore;
using SharedKernel.EventSourcing;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents.Tours;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Domain.Tours;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Tours;

/// <summary>Verifies that a Catalog message that loses a race fails once and that its next delivery finishes the work.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class CatalogRedeliveryPostgreSqlTests(HostedTestFixture shared)
{
    private const string EventTable = "event_sourcing.events";

    [Fact]
    public async Task A_retirement_that_meets_an_edit_of_the_tour_is_delivered_again_after_one_second()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var editor = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var tour = await editor.SeedDraft(ct);
        var update = new CatalogTourPresentationUpdate(tour.Title, tour.Slug, "Ride the Andes.", "", "", "", "");
        var retirement = new AdminTourRetiredIntegrationEvent(
            Guid.CreateVersion7(), TimeProvider.System.GetUtcNow(), tour.AdminTourId, Guid.CreateVersion7());
        await using var worker = await CatalogTransportWorker.Start(database, ct);
        await using var gate = await TableInsertLock.Take(database.ConnectionString, EventTable, ct);

        // Act
        var edit = editor.Writer.UpdatePresentation(tour.Id, update, 1, ct).AsTask();
        await gate.WaitForWaiters(1, ct);
        await worker.Send(retirement, ct);
        await gate.WaitForWaiters(2, ct);
        await gate.Commit(ct);
        var edited = await edit;
        var lost = await worker.WaitForAttempt(retirement.EventId, failedAttempts: 1, ct);
        worker.AdvanceTo(lost.RetryAt.ShouldNotBeNull());
        var delivered = await worker.WaitForAttempt(retirement.EventId, failedAttempts: 2, ct);

        // Assert
        edited.IsSuccess.ShouldBeTrue();
        lost.Processed.ShouldBeFalse();
        lost.Poisoned.ShouldBeFalse();
        var delay = lost.RetryAt - lost.AttemptedAt;
        delay.ShouldBe(TimeSpan.FromSeconds(1));
        delivered.Processed.ShouldBeTrue();
        var events = await editor.Events.Load(CatalogTourStreamIds.FromAdminTourId(tour.AdminTourId), afterRevision: StreamRevision.From(1), ct);
        events.OrderBy(envelope => envelope.Revision.Value).Select(envelope => envelope.Data.GetType())
            .ShouldBe([typeof(CatalogTourPresentationChanged), typeof(CatalogTourRetired)]);
        var markers = await editor.Database.CatalogTourRetirements.CountAsync(marker => marker.AdminTourId == tour.AdminTourId, ct);
        markers.ShouldBe(1);
    }

    [Theory]
    [InlineData(EventTable)]
    [InlineData("\"CatalogTourRetirements\"")]
    public async Task Of_two_deliveries_of_one_retirement_at_the_same_time_the_late_one_fails_and_its_repeat_changes_nothing(string table)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var first = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        await using var second = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var tour = await first.SeedDraft(ct);
        var retirement = new AdminTourRetiredIntegrationEvent(
            Guid.CreateVersion7(), TimeProvider.System.GetUtcNow(), tour.AdminTourId, Guid.CreateVersion7());
        var repeated = retirement with
        {
            EventId = Guid.CreateVersion7()
        };
        await using var gate = await TableInsertLock.Take(database.ConnectionString, table, ct);

        // Act
        var firstDelivery = Record.ExceptionAsync(async () => await first.Deliver(retirement, ct)).AsTask();
        await gate.WaitForWaiters(1, ct);
        var secondDelivery = Record.ExceptionAsync(async () => await second.Deliver(repeated, ct)).AsTask();
        await gate.WaitForWaiters(2, ct);
        await gate.Commit(ct);
        var outcomes = await Task.WhenAll(firstDelivery, secondDelivery);
        await using var redelivery = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        redelivery.AdvanceToNextDelivery();
        await redelivery.Deliver(outcomes[0] is null ? repeated : retirement, ct);

        // Assert
        outcomes.Count(static outcome => outcome is null).ShouldBe(1);
        var events = await first.Events.Load(CatalogTourStreamIds.FromAdminTourId(tour.AdminTourId), afterRevision: StreamRevision.From(1), ct);
        events.ShouldHaveSingleItem().Data.ShouldBe(new CatalogTourRetired(tour.AdminTourId, retirement.RetirementId));
        var markers = await first.Database.CatalogTourRetirements.CountAsync(marker => marker.AdminTourId == tour.AdminTourId, ct);
        markers.ShouldBe(1);
        var completions = await first.CountOutbox(ct);
        completions.ShouldBe(1L);
    }

    [Fact]
    public async Task A_placement_wake_and_the_projection_worker_that_meet_show_the_gallery_after_one_more_run_of_each()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var inbox = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        await using var projector = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var tour = await inbox.SeedDraft(ct);
        var photo = PublicMediaImageTestFactory.CreateReadyImage(tour.Id, "one.jpg", "one-640.jpg", "sha256:one", "One", 0, isCover: true);
        await inbox.Images.Upsert(photo, GalleryEditPermit.Unrestricted, ct);
        var queued = await inbox.Writer.QueueGallery(tour.Id, [photo.Id], photo.Id, 1, 0, canPublish: false, ct);
        var intent = await inbox.Intents.GetIntent(tour.Id, queued.Value, ct);
        var wake = await inbox.GetWake(intent.ShouldNotBeNull().Id, ct);
        await using var gate = await TableInsertLock.Take(database.ConnectionString, "\"CatalogTourReadModels\"", ct);

        // Act
        var delivery = Record.ExceptionAsync(async () => await inbox.Handler.Handle(wake, ct)).AsTask();
        await gate.WaitForWaiters(1, ct);
        var projection = Record.ExceptionAsync(async () => _ = await projector.Runner.Project(ct)).AsTask();
        await gate.WaitForWaiters(2, ct);
        await gate.Commit(ct);
        var outcomes = await Task.WhenAll(delivery, projection);
        await using var next = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        next.AdvanceToNextDelivery();
        await next.Handler.Handle(wake, ct);
        _ = await next.Runner.Project(ct);
        var remaining = await next.Runner.Project(ct);

        // Assert
        outcomes.Count(static outcome => outcome is null).ShouldBe(1);
        remaining.ShouldBe(0);
        var events = await next.Events.Load(CatalogTourStreamIds.FromAdminTourId(tour.AdminTourId), afterRevision: StreamRevision.From(1), ct);
        _ = events.ShouldHaveSingleItem().Data.ShouldBeOfType<CatalogTourGalleryChanged>();
        var shown = await next.ReadTour(tour.Id, ct);
        shown.GalleryPhotoIds.ShouldBe([photo.Id]);
        shown.StreamVersion.ShouldBe(2);
    }
}
