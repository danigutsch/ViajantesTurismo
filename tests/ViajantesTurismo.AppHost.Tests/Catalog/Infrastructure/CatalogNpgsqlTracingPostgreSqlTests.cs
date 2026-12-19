using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using OpenTelemetry;
using SharedKernel.Testing;
using ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Tours;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure;

/// <summary>Verifies what the Catalog data source reports about its commands.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class CatalogNpgsqlTracingPostgreSqlTests(HostedTestFixture shared)
{
    [Fact]
    [Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
    public async Task Catalog_npgsql_tracing_remains_enabled_without_first_response_or_parameter_values()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var scenario = await CatalogGalleryIntentPostgreSqlScenario.Create(database.ConnectionString, ct);
        var connection = scenario.Database.Database.GetDbConnection();
        await scenario.Database.Database.OpenConnectionAsync(ct);
        await using var command = (NpgsqlCommand)connection.CreateCommand();
        command.CommandText = "SELECT CAST(@sentinel AS text);";
        var sentinel = $"private-{Guid.CreateVersion7()}";
        var stoppedActivities = new ConcurrentQueue<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = static source => string.Equals(source.Name, "Npgsql", StringComparison.Ordinal),
            Sample = static (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            SampleUsingParentId = static (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = stoppedActivities.Enqueue,
        };
        _ = command.Parameters.AddWithValue("sentinel", sentinel);
        ActivitySource.AddActivityListener(listener);
        using var parent = new Activity("catalog.npgsql.privacy-test");
        parent.SetIdFormat(ActivityIdFormat.W3C);
        parent.Start();
        var parentSpanId = parent.SpanId;
        var traceId = parent.TraceId;

        // WHY: the raw driver span must stay available to the test listener before export redaction.
        using var suppression = SuppressInstrumentationScope.Begin();

        // Act
        var result = await command.ExecuteScalarAsync(ct);

        // Assert
        result.ShouldBe(sentinel);
        var commandActivity = stoppedActivities.ShouldHaveSingleItem(activity =>
            activity.TraceId == traceId
            && activity.ParentSpanId == parentSpanId
            && activity.GetTagItem("db.query.text") is not null);
        commandActivity.Source.Name.ShouldBe("Npgsql");
        commandActivity.Kind.ShouldBe(ActivityKind.Client);
        commandActivity.GetTagItem("db.query.text").ShouldBe("SELECT CAST(@sentinel AS text);");
        commandActivity.Events.ShouldNotContain(static activityEvent =>
            string.Equals(activityEvent.Name, "received-first-response", StringComparison.Ordinal));
        commandActivity.TagObjects.ShouldNotContain(attribute =>
            attribute.Key.Contains(sentinel, StringComparison.Ordinal)
            || (attribute.Value?.ToString()?.Contains(sentinel, StringComparison.Ordinal) ?? false));
        commandActivity.Events.SelectMany(static activityEvent => activityEvent.Tags).ShouldNotContain(attribute =>
            attribute.Key.Contains(sentinel, StringComparison.Ordinal)
            || (attribute.Value?.ToString()?.Contains(sentinel, StringComparison.Ordinal) ?? false));
    }
}
