using Microsoft.EntityFrameworkCore;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Tours;

/// <summary>Verifies that Gallery retains its original acceptance time independently of delivery retention.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class CatalogGalleryAcceptancePostgreSqlTests(HostedTestFixture shared)
{
    [Fact]
    public async Task Read_retains_the_original_acceptance_time_after_the_wake_is_removed()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var tour = await scenario.SeedDraft(ct);
        var photo = PublicMediaImageTestFactory.CreateReadyImage(tour.Id, "first.jpg", "first.jpg", "sha256:first", "First", 0, true);
        await scenario.Images.Upsert(photo, GalleryEditPermit.Unrestricted, ct);
        var queued = await scenario.Writer.QueueGallery(tour.Id, [photo.Id], photo.Id, 1, 0, canPublish: false, ct);
        var sequence = queued.Value;
        var intent = await scenario.Intents.GetIntent(tour.Id, sequence, ct);
        var wake = await scenario.GetWake(intent.ShouldNotBeNull().Id, ct);

        // Act
        var pending = await scenario.ProcessStatus.Read(tour.Id, sequence, ct);
        var storedAcceptance = await scenario.Database.Database.SqlQuery<DateTimeOffset?>($"""
            SELECT "AcceptedAtUtc" AS "Value" FROM "CatalogGalleryPlacementIntents"
            WHERE "CatalogTourId" = {tour.Id} AND "Sequence" = {sequence}
            """).SingleAsync(ct);
        await scenario.Handler.Handle(wake, ct);
        var removed = await scenario.Database.Database.ExecuteSqlAsync($"""
            DELETE FROM messaging.outbox_messages WHERE "EventId" = {wake.EventId.ToString("D")}
            """, ct);
        var applied = await scenario.ProcessStatus.Read(tour.Id, sequence, ct);

        // Assert
        var expected = wake.OccurredAt.AddTicks(-(wake.OccurredAt.Ticks % 10));
        storedAcceptance.ShouldBe(expected);
        var queuedStatus = pending.ShouldNotBeNull();
        queuedStatus.Status.ShouldBe(CatalogGalleryPlacementStatusDto.Pending);
        queuedStatus.AcceptedAt.ShouldBe(expected);
        queuedStatus.RecordedAt.ShouldBeNull();
        removed.ShouldBe(1);
        var appliedStatus = applied.ShouldNotBeNull();
        appliedStatus.Status.ShouldBe(CatalogGalleryPlacementStatusDto.Applied);
        appliedStatus.AcceptedAt.ShouldBe(expected);
        appliedStatus.RecordedAt.ShouldNotBeNull();
    }

}
