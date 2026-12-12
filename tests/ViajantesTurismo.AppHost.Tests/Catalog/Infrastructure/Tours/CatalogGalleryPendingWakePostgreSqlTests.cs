using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Tours;

/// <summary>Verifies the bounded pending wake metadata for a concrete Gallery placement.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class CatalogGalleryPendingWakePostgreSqlTests(HostedTestFixture shared)
{
    [Fact]
    public async Task Workflow_lookup_returns_only_pending_correlated_wakes_owned_by_the_placement()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var tour = await scenario.SeedDraft(ct);
        var foreignTour = await scenario.SeedDraft("foreign-tour", "Foreign tour", ct);
        var (workflowId, sequence) = await scenario.QueuePhoto(tour.Id, ct);
        var (foreignWakeId, foreignSequence) = await scenario.QueuePhoto(foreignTour.Id, ct);
        var uncorrelatedWakeId = await scenario.EnqueueUncorrelatedWake(tour.Id, sequence, ct);
        var relational = scenario.Database.Database;
        var matchedForeign = await relational.ExecuteSqlAsync($"""
            UPDATE messaging.outbox_messages SET "WorkflowCorrelationId" = {workflowId}
            WHERE "EventId" = {foreignWakeId.ToString("D")}
            """, ct);
        var uncorrelatedWorkflow = await scenario.ReadWakeWorkflowId(uncorrelatedWakeId, ct);

        // Act
        var pending = await scenario.GalleryOperations.ReadPendingWakesByWorkflow(workflowId, ct);
        var unknown = await scenario.GalleryOperations.ReadPendingWakesByWorkflow(Guid.CreateVersion7(), ct);
        var published = await relational.ExecuteSqlAsync($"""
            UPDATE messaging.outbox_messages SET "PublishedAt" = "EnqueuedAt"
            WHERE "EventId" = {workflowId.ToString("D")}
            """, ct);
        var afterPublication = await scenario.GalleryOperations.ReadPendingWakesByWorkflow(workflowId, ct);
        var placement = await scenario.GalleryOperations.Read(tour.Id, sequence, ct);

        // Assert
        foreignSequence.ShouldBe(sequence);
        matchedForeign.ShouldBe(1);
        uncorrelatedWorkflow.ShouldBeNull();
        pending.ShouldHaveSingleItem().EventId.ShouldBe(workflowId);
        unknown.ShouldBeEmpty();
        published.ShouldBe(1);
        afterPublication.ShouldBeEmpty();
        placement.ShouldNotBeNull().RelatedPendingWakes.ShouldBeNull();
    }

    [Fact]
    public async Task Related_pending_wakes_are_scoped_to_the_placement_and_respect_delivery_retention()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var first = await scenario.SeedDraft(ct);
        var second = await scenario.SeedDraft("other-tour", "Other tour", ct);
        var (wakeId, sequence) = await scenario.QueuePhoto(first.Id, ct);
        var (otherId, otherSequence) = await scenario.QueuePhoto(second.Id, ct);
        otherSequence.ShouldBe(sequence);
        var wakeEventId = wakeId.ToString("D");
        var retiredWakeId = otherId.ToString("D");
        var lastAttempt = DateTimeOffset.UnixEpoch.AddDays(20);
        var nextAttempt = lastAttempt.AddSeconds(30);
        var staged = await scenario.Database.Database.ExecuteSqlAsync($"""
            UPDATE messaging.outbox_messages
            SET "PublishAttempts" = 2, "LastPublishAttemptAt" = {lastAttempt},
                "NextPublishAttemptAt" = CASE "EventId"
                    WHEN {wakeEventId} THEN {nextAttempt}
                    ELSE {nextAttempt.AddSeconds(-5)}
                END,
                "LastPublishError" = 'private synthetic error'
            WHERE "EventId" IN ({wakeEventId}, {retiredWakeId})
            """, ct);
        staged.ShouldBe(2);
        await scenario.Retire(second, ct);
        var wake = await scenario.GetWake(wakeId, ct);

        // Act
        var beforeDue = await scenario.GalleryOperations.ReadRetryHealth(nextAttempt.AddSeconds(-1), ct);
        var onDeadline = await scenario.GalleryOperations.ReadRetryHealth(nextAttempt.ToOffset(TimeSpan.FromHours(1)), ct);
        var before = await scenario.GalleryOperations.Read(first.Id, sequence, ct);
        var unrelated = await scenario.GalleryOperations.Read(second.Id, otherSequence, ct);
        var missing = await scenario.GalleryOperations.Read(first.Id, sequence + 1, ct);
        await scenario.Handler.Handle(wake, ct);
        var afterCommit = await scenario.GalleryOperations.ReadRetryHealth(nextAttempt, ct);
        var applied = await scenario.GalleryOperations.Read(first.Id, sequence, ct);
        await scenario.Database.Database.ExecuteSqlAsync($"""
            UPDATE messaging.outbox_messages SET "PublishedAt" = {nextAttempt} WHERE "EventId" = {wakeEventId}
            """, ct);
        var afterPublication = await scenario.GalleryOperations.Read(first.Id, sequence, ct);

        // Assert
        beforeDue.DuePlacementCount.ShouldBe(0L);
        beforeDue.OldestDueAt.ShouldBeNull();
        onDeadline.DuePlacementCount.ShouldBe(1L);
        onDeadline.OldestDueAt.ShouldBe(nextAttempt);
        afterCommit.ShouldBe(beforeDue);
        var accepted = before.ShouldNotBeNull();
        accepted.OriginalWake.ShouldNotBeNull().PublishedAt.ShouldBeNull();
        var acceptedJson = JsonSerializer.SerializeToElement(accepted, JsonSerializerOptions.Web);
        var retry = acceptedJson.GetProperty("relatedPendingWakes").EnumerateArray().ToArray().ShouldHaveSingleItem();
        retry.GetProperty("eventId").GetGuid().ShouldBe(wakeId);
        var retryFields = retry.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal).ToArray();
        retryFields.ShouldBe(["eventId", "failedAttempts", "lastAttemptAt", "nextAttemptAt", "recordedAt"]);
        retry.GetProperty("failedAttempts").GetInt32().ShouldBe(2);
        retry.GetProperty("lastAttemptAt").GetDateTimeOffset().ShouldBe(lastAttempt);
        retry.GetProperty("nextAttemptAt").GetDateTimeOffset().ShouldBe(nextAttempt);

        missing.ShouldBeNull();
        var unrelatedJson = JsonSerializer.SerializeToElement(unrelated.ShouldNotBeNull(), JsonSerializerOptions.Web);
        var otherWake = unrelatedJson.GetProperty("relatedPendingWakes").EnumerateArray().ToArray().ShouldHaveSingleItem();
        otherWake.GetProperty("eventId").GetGuid().ShouldBe(otherId);

        var terminal = applied.ShouldNotBeNull();
        terminal.Status.ShouldBe(CatalogGalleryPlacementStatusDto.Applied);
        terminal.CausationEventId.ShouldBe(wakeId);
        terminal.TriggeringWakeEventId.ShouldBe(wakeId);
        var terminalJson = JsonSerializer.SerializeToElement(terminal, JsonSerializerOptions.Web);
        var retainedTrigger = terminalJson.GetProperty("triggeringWake");
        retainedTrigger.GetProperty("failedAttempts").GetInt32().ShouldBe(2);
        retainedTrigger.GetProperty("nextAttemptAt").GetDateTimeOffset().ShouldBe(nextAttempt);
        var survivingWake = terminalJson.GetProperty("relatedPendingWakes").EnumerateArray().ToArray().ShouldHaveSingleItem();
        survivingWake.GetProperty("eventId").GetGuid().ShouldBe(wakeId);

        var published = afterPublication.ShouldNotBeNull();
        published.Status.ShouldBe(CatalogGalleryPlacementStatusDto.Applied);
        published.OriginalWake.ShouldNotBeNull().PublishedAt.ShouldBe(nextAttempt);
        var publishedJson = JsonSerializer.SerializeToElement(published, JsonSerializerOptions.Web);
        publishedJson.TryGetProperty("relatedPendingWakes", out _).ShouldBeFalse();
    }
}
