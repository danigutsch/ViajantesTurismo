using Microsoft.AspNetCore.Components;
using SharedKernel.AspNetCore.Authentication.Bff;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

[TestScope(TestScope.Component)]
public sealed class WorkflowTraceSignalTests : BunitContext
{
    private const string Terminal = "99999999-8888-7777-6666-555555555555";

    public WorkflowTraceSignalTests()
    {
        Services.AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 11, 28, 10, 15, 0, TimeSpan.Zero)));
        JSInterop.SetupVoid("Blazor._internal.domWrapper.focus", _ => true).SetVoidResult();
    }

    [Fact]
    public async Task An_applied_placement_shows_its_outcome_and_a_retrying_outbox_candidate()
    {
        // Arrange
        using var scenario = new WorkflowTraceScenario(this)
        {
            Placement = $$$"""
                {"catalogTourId":"{{{WorkflowTraceScenario.Tour}}}","sequence":2,"intentId":"{{{WorkflowTraceScenario.Workflow}}}","status":1,
                 "revision":4,"acceptedAt":"2026-11-28T10:00:00Z","terminalAt":"2026-11-28T10:06:00Z","terminalEventId":"{{{Terminal}}}",
                 "originalWake":{"recordedAt":"2026-11-28T10:00:00Z","publishedAt":"2026-11-28T10:01:00Z","failedAttempts":0,
                                 "lastAttemptAt":null,"nextAttemptAt":null}}
                """,
            Wakes = "[]",
            Deliveries = """{"rows":[],"nextRecordedAt":null,"nextStorageId":null}""",
            Outbox = $$"""
                {"rows":[{"storageId":"33333333-3333-3333-3333-333333333333","eventId":"admin-event","eventType":"Tours.Changed+V1",
                  "workflowCorrelationId":"{{WorkflowTraceScenario.Workflow}}","recordedAt":"2026-11-28T09:59:00Z","attempts":1,
                  "lastAttemptAt":"2026-11-28T10:02:00Z","nextAttemptAt":"2026-11-28T10:20:00Z"}],"nextRecordedAt":null,"nextStorageId":null}
                """,
        };
        var page = Render<WorkflowTrace>();

        // Act
        await page.Find("#workflow-trace-id").ChangeAsync(new ChangeEventArgs { Value = WorkflowTraceScenario.Workflow });
        await page.Find("form").SubmitAsync();

        // Assert
        var saga = page.Find("section[aria-labelledby='workflow-saga-heading']").TextContent;
        saga.ShouldContain("Applied", StringComparison.Ordinal);
        saga.ShouldContain(Terminal, StringComparison.Ordinal);
        saga.ShouldContain("None", StringComparison.Ordinal);
        var candidates = page.FindAll("section[aria-labelledby='workflow-candidates-heading'] li").Select(item => item.TextContent).ToArray();
        candidates.ShouldBe(["An Admin outbox publication for this workflow is retrying."]);
        var timeline = page.FindAll("tbody tr").Select(row => row.TextContent).ToArray();
        timeline.ShouldContain(row => row.Contains("Placement outcome: Applied", StringComparison.Ordinal));
        timeline.ShouldContain(row => row.Contains("Publication failed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_pending_placement_without_a_queued_wake_is_a_missed_wake_candidate()
    {
        // Arrange
        using var scenario = new WorkflowTraceScenario(this)
        {
            Placement = $$$"""
                {"catalogTourId":"{{{WorkflowTraceScenario.Tour}}}","sequence":2,"intentId":"{{{WorkflowTraceScenario.Workflow}}}","status":0,
                 "revision":null,"acceptedAt":"2026-11-28T10:00:00Z","terminalAt":null,
                 "originalWake":{"recordedAt":"2026-11-28T10:00:00Z","publishedAt":"2026-11-28T10:01:00Z","failedAttempts":0,
                                 "lastAttemptAt":null,"nextAttemptAt":null}}
                """,
            Wakes = "[]",
            Deliveries = """{"rows":[],"nextRecordedAt":null,"nextStorageId":null}""",
        };
        var page = Render<WorkflowTrace>();

        // Act
        await page.Find("#workflow-trace-id").ChangeAsync(new ChangeEventArgs { Value = WorkflowTraceScenario.Workflow });
        await page.Find("form").SubmitAsync();

        // Assert
        var candidates = page.FindAll("section[aria-labelledby='workflow-candidates-heading'] li").Select(item => item.TextContent).ToArray();
        candidates.ShouldBe(["The placement is pending, but no Gallery wake remains queued."]);
    }

    [Fact]
    public async Task An_expired_session_marks_both_gallery_sources_unavailable()
    {
        // Arrange
        using var scenario = new WorkflowTraceScenario(this) { GalleryFailure = new UserTokenUnavailableException("synthetic-token-failure") };
        var page = Render<WorkflowTrace>();

        // Act
        await page.Find("#workflow-trace-id").ChangeAsync(new ChangeEventArgs { Value = WorkflowTraceScenario.Workflow });
        await page.Find("form").SubmitAsync();

        // Assert
        page.Find("section[aria-labelledby='workflow-saga-heading'] [role='status']").TextContent
            .ShouldBe("Gallery placement status is unavailable.");
        var alert = page.Find("section[aria-labelledby='workflow-timeline-heading'] [role='alert']").TextContent;
        alert.ShouldContain("Gallery placement, Gallery wakes", StringComparison.Ordinal);
        page.Markup.ShouldNotContain("synthetic-token-failure", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(2, "Rejected after publication")]
    [InlineData(3, "Closed by retirement")]
    public async Task Rejected_and_retired_placements_use_operator_labels(int status, string label)
    {
        // Arrange
        using var scenario = new WorkflowTraceScenario(this)
        {
            Placement = $$$"""
                {"catalogTourId":"{{{WorkflowTraceScenario.Tour}}}","sequence":2,"intentId":"{{{WorkflowTraceScenario.Workflow}}}","status":{{{status}}},
                 "revision":4,"acceptedAt":"2026-11-28T10:00:00Z","terminalAt":"2026-11-28T10:06:00Z","terminalEventId":"{{{Terminal}}}"}
                """,
            Wakes = "[]",
        };
        var page = Render<WorkflowTrace>();

        // Act
        await page.Find("#workflow-trace-id").ChangeAsync(new ChangeEventArgs { Value = WorkflowTraceScenario.Workflow });
        await page.Find("form").SubmitAsync();

        // Assert
        page.Find("section[aria-labelledby='workflow-saga-heading']").TextContent.ShouldContain(label, StringComparison.Ordinal);
    }
}
