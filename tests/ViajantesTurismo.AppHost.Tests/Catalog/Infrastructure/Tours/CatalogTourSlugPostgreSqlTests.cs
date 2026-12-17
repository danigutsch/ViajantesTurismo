using SharedKernel.EventSourcing;
using SharedKernel.Npgsql.Testing;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents.Tours;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Domain.Tours;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Tours;

/// <summary>Verifies that PostgreSQL decides who owns a public tour address when the event is committed.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class CatalogTourSlugPostgreSqlTests(HostedTestFixture shared)
{
    private const string EventTable = "event_sourcing.events";

    [Fact]
    public async Task An_event_that_takes_the_address_of_another_tour_is_not_committed()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var holder = await scenario.SeedDraft("andes", "Andes", ct);
        var mover = await scenario.SeedDraft("alps", "Alps", ct);
        var stream = CatalogTourStreamIds.FromAdminTourId(mover.AdminTourId);
        var changed = new CatalogTourPresentationChanged(mover.Id, "Alps", holder.Slug, "", "", "", "", "");

        // Act
        Func<Task> take = async () => await scenario.Events.Append(stream, ExpectedStreamRevision.From(StreamRevision.From(1)), [changed], ct);
        Func<Task> takeForCause = async () => await scenario.Events.Append(
            stream, ExpectedStreamRevision.From(StreamRevision.From(1)), [changed], causationEventId: Guid.CreateVersion7(), ct);

        // Assert
        _ = await take.ShouldThrow<CatalogTourSlugConflictException>();
        _ = await takeForCause.ShouldThrow<CatalogTourSlugConflictException>();
        var events = await scenario.Events.Load(stream, afterRevision: null, ct);
        events.ShouldHaveSingleItem().Data.ShouldBeOfType<CatalogTourDraftCreated>();
    }

    [Fact]
    public async Task Of_two_tours_that_move_to_one_address_at_the_same_time_only_the_first_is_saved()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var first = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        await using var second = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var andes = await first.SeedDraft("andes", "Andes", ct);
        var alps = await first.SeedDraft("alps", "Alps", ct);
        var update = new CatalogTourPresentationUpdate("Summer ride", "summer-ride", "Ride with us.", "", "", "", "");
        await using var gate = await TableInsertLock.Take(database.DataSource, [EventTable], ct);

        // Act
        var moveAndes = Record.ExceptionAsync(async () => _ = await first.Writer.UpdatePresentation(andes.Id, update, 1, ct)).AsTask();
        var moveAlps = Record.ExceptionAsync(async () => _ = await second.Writer.UpdatePresentation(alps.Id, update, 1, ct)).AsTask();
        await gate.WaitForWaiters(2, ct);
        await gate.Commit(ct);
        var outcomes = await Task.WhenAll(moveAndes, moveAlps);

        // Assert
        outcomes.Count(static outcome => outcome is null).ShouldBe(1);
        outcomes.Count(static outcome => outcome is CatalogTourSlugConflictException).ShouldBe(1);
        var tours = await first.Tours.ListTours(ct);
        tours.Count(static tour => tour.Slug == "summer-ride").ShouldBe(1);
    }

    [Fact]
    public async Task The_tour_list_shows_the_address_that_another_editor_saved()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var reader = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        await using var editor = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var andes = await reader.SeedDraft("andes", "Andes", ct);
        var update = new CatalogTourPresentationUpdate("Summer ride", "summer-ride", "Ride with us.", "", "", "", "");
        var moved = await editor.Writer.UpdatePresentation(andes.Id, update, 1, ct);

        // Act
        var tours = await reader.Tours.ListTours(ct);

        // Assert
        moved.IsSuccess.ShouldBeTrue();
        tours.ShouldHaveSingleItem().Slug.ShouldBe("summer-ride");
    }

    [Fact]
    public async Task Of_two_new_tours_with_one_preferred_address_the_second_gets_its_own_address()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var first = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        await using var second = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var now = TimeProvider.System.GetUtcNow();
        var andes = new AdminTourCreatedIntegrationEvent(Guid.CreateVersion7(), now, Guid.CreateVersion7(), "andes", "Andes");
        var other = new AdminTourCreatedIntegrationEvent(Guid.CreateVersion7(), now, Guid.CreateVersion7(), "andes", "Andes again");
        await using var gate = await TableInsertLock.Take(database.DataSource, [EventTable], ct);

        // Act
        var deliverFirst = first.Deliver(andes, ct).AsTask();
        var deliverSecond = second.Deliver(other, ct).AsTask();
        await gate.WaitForWaiters(2, ct);
        await gate.Commit(ct);
        await Task.WhenAll(deliverFirst, deliverSecond);
        await first.Runner.Project(ct);

        // Assert
        var tours = await first.Tours.ListTours(ct);
        tours.Count.ShouldBe(2);
        tours.Count(static tour => tour.Slug == "andes").ShouldBe(1);
        tours.Count(static tour => tour.Slug == $"tour-{tour.CatalogTourId:N}").ShouldBe(1);
    }

    [Fact]
    public async Task An_address_is_free_again_once_its_tour_moved_away()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var andes = await scenario.SeedDraft("andes", "Andes", ct);
        var alps = await scenario.SeedDraft("alps", "Alps", ct);
        var away = new CatalogTourPresentationUpdate("Andes", "andes-classic", "", "", "", "", "");
        var take = new CatalogTourPresentationUpdate("Alps", "andes", "", "", "", "", "");

        // Act
        var moved = await scenario.Writer.UpdatePresentation(andes.Id, away, 1, ct);
        var taken = await scenario.Writer.UpdatePresentation(alps.Id, take, 1, ct);

        // Assert
        moved.IsSuccess.ShouldBeTrue();
        taken.IsSuccess.ShouldBeTrue();
        taken.Value.Slug.ShouldBe("andes");
    }
}
