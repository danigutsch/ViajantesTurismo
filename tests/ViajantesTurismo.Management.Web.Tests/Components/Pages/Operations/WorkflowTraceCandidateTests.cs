using Microsoft.AspNetCore.Components;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class WorkflowTraceCandidateTests : BunitContext
{
    private const string EmptyRows = """{"rows":[],"nextRecordedAt":null,"nextStorageId":null}""";

    private const string PendingWithoutOwnRetry = $$$"""
        {"catalogTourId":"{{{WorkflowTraceScenario.Tour}}}","sequence":2,"intentId":"{{{WorkflowTraceScenario.Workflow}}}","status":0,
         "revision":null,"acceptedAt":"2026-11-28T10:00:00Z","terminalAt":null,
         "originalWake":{"recordedAt":"2026-11-28T10:00:00Z","publishedAt":null,"failedAttempts":0,
                         "lastAttemptAt":null,"nextAttemptAt":null}}
        """;

    public WorkflowTraceCandidateTests()
    {
        Services.AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 11, 28, 10, 15, 0, TimeSpan.Zero)));
        JSInterop.SetupVoid("Blazor._internal.domWrapper.focus", _ => true).SetVoidResult();
    }

    [Theory]
    [InlineData(2, "2026-11-28T10:10:00Z", true)]
    [InlineData(2, "2026-11-28T10:20:00Z", false)]
    [InlineData(1, "2026-11-28T10:10:00Z", false)]
    public async Task A_queued_wake_is_a_retry_candidate_only_after_repeated_failures_with_its_retry_due(int failedAttempts, string nextAttemptAt, bool candidate)
    {
        // Arrange
        using var scenario = new WorkflowTraceScenario(this)
        {
            Placement = PendingWithoutOwnRetry,
            Wakes = $$"""[{"eventId":"{{WorkflowTraceScenario.Workflow}}","recordedAt":"2026-11-28T10:00:00Z","failedAttempts":{{failedAttempts}},"lastAttemptAt":"2026-11-28T10:05:00Z","nextAttemptAt":"{{nextAttemptAt}}"}]""",
            Deliveries = EmptyRows,
        };
        var page = Render<WorkflowTrace>();

        // Act
        await page.Find("#workflow-trace-id").ChangeAsync(new ChangeEventArgs { Value = WorkflowTraceScenario.Workflow });
        await page.Find("form").SubmitAsync();

        // Assert
        var candidates = page.FindAll("section[aria-labelledby='workflow-candidates-heading'] li").Select(item => item.TextContent).ToArray();
        candidates.Contains("Repeated Gallery wake retry is due.").ShouldBe(candidate);
        candidates.ShouldNotContain("The placement is pending, but no Gallery wake remains queued.");
        page.FindAll("tbody tr").Select(row => row.TextContent).ShouldContain(row => row.Contains("Wake publication failed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_delivery_that_is_still_retrying_is_listed_as_a_failed_consumption_without_a_terminal_candidate()
    {
        // Arrange
        using var scenario = new WorkflowTraceScenario(this)
        {
            Placement = PendingWithoutOwnRetry,
            Wakes = $$"""[{"eventId":"{{WorkflowTraceScenario.Workflow}}","recordedAt":"2026-11-28T10:00:00Z","failedAttempts":0,"lastAttemptAt":null,"nextAttemptAt":null}]""",
            Deliveries = $$"""
                {"rows":[{"storageId":"22222222-2222-2222-2222-222222222222","eventId":"admin-event","eventType":"Tours.Changed+V1",
                  "workflowCorrelationId":"{{WorkflowTraceScenario.Workflow}}","recordedAt":"2026-11-28T09:00:00Z","attempts":2,
                  "lastAttemptAt":"2026-11-28T09:30:00Z","nextAttemptAt":"2026-11-28T10:30:00Z","terminalAt":null}],
                 "nextRecordedAt":null,"nextStorageId":null}
                """,
        };
        var page = Render<WorkflowTrace>();

        // Act
        await page.Find("#workflow-trace-id").ChangeAsync(new ChangeEventArgs { Value = WorkflowTraceScenario.Workflow });
        await page.Find("form").SubmitAsync();

        // Assert
        var timeline = page.FindAll("tbody tr").Select(row => row.TextContent).ToArray();
        timeline.ShouldContain(row => row.Contains("Consumption failed", StringComparison.Ordinal));
        timeline.Count(row => row.Contains("Terminal consumption failure", StringComparison.Ordinal)).ShouldBe(0);
        var candidates = page.FindAll("section[aria-labelledby='workflow-candidates-heading'] li").Select(item => item.TextContent).ToArray();
        candidates.ShouldNotContain("A Catalog delivery for this workflow reached terminal failure.");
    }
}
