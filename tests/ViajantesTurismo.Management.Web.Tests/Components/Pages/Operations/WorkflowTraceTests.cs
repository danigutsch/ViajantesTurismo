using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

[TestScope(TestScope.Component)]
public sealed class WorkflowTraceTests : BunitContext
{
    public WorkflowTraceTests()
    {
        Services.AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 11, 28, 10, 15, 0, TimeSpan.Zero)));
        JSInterop.SetupVoid("Blazor._internal.domWrapper.focus", _ => true).SetVoidResult();
    }

    [Fact]
    public void The_trace_page_requires_the_admin_role()
    {
        // Arrange
        var pageType = typeof(WorkflowTrace);

        // Act
        var route = pageType.GetCustomAttributes(typeof(RouteAttribute), false).OfType<RouteAttribute>().ShouldHaveSingleItem();
        var authorization = pageType.GetCustomAttributes(typeof(AuthorizeAttribute), false).OfType<AuthorizeAttribute>().ShouldHaveSingleItem();

        // Assert
        route.Template.ShouldBe("/operations/workflows");
        authorization.Roles.ShouldBe("Admin");
    }

    [Fact]
    public async Task A_trace_shows_saga_state_candidates_and_a_merged_metadata_timeline()
    {
        // Arrange
        using var scenario = new WorkflowTraceScenario(this);
        var page = Render<WorkflowTrace>();

        // Act
        await page.Find("#workflow-trace-id").ChangeAsync(new ChangeEventArgs { Value = $" {WorkflowTraceScenario.Workflow} " });
        await page.Find("form").SubmitAsync();

        // Assert
        var saga = page.Find("section[aria-labelledby='workflow-saga-heading']").TextContent;
        saga.ShouldContain(WorkflowTraceScenario.Workflow, StringComparison.Ordinal);
        saga.ShouldContain($"Catalog tour {WorkflowTraceScenario.Tour}, placement 2", StringComparison.Ordinal);
        saga.ShouldContain("Pending", StringComparison.Ordinal);
        saga.ShouldContain("No committed outcome", StringComparison.Ordinal);
        saga.ShouldContain("2026-11-28 10:10:00Z", StringComparison.Ordinal);
        var download = page.Find("a[download]").GetAttribute("href");
        download.ShouldBe($"/operations/gallery/{WorkflowTraceScenario.Tour}/placements/2/diagnostics");
        var candidates = page.FindAll("section[aria-labelledby='workflow-candidates-heading'] li").Select(item => item.TextContent).ToArray();
        candidates.ShouldBe(["Repeated Gallery wake retry is due.", "A Catalog delivery for this workflow reached terminal failure."]);
        var timeline = page.FindAll("tbody tr").Select(row => row.TextContent).ToArray();
        timeline.ShouldHaveCount(5);
        timeline[0].ShouldContain("Delivery received", StringComparison.Ordinal);
        timeline[^1].ShouldContain("Wake publication failed", StringComparison.Ordinal);
        page.Markup.ShouldNotContain("payload", StringComparison.OrdinalIgnoreCase);
        scenario.Paths.ShouldContain($"/api/v1/catalog/operations/gallery/workflows/{WorkflowTraceScenario.Workflow}/pending-wakes");
    }

    [Fact]
    public void A_linked_workflow_with_no_placement_and_an_unavailable_source_reports_both()
    {
        // Arrange
        using var scenario = new WorkflowTraceScenario(this)
        {
            Placement = null,
            Wakes = "[]",
            Deliveries = """{"rows":[],"nextRecordedAt":null,"nextStorageId":null}""",
            OutboxStatus = HttpStatusCode.Forbidden,
        };
        var navigation = this.GetNavigationManager();
        navigation.NavigateTo($"operations/workflows?workflowId={WorkflowTraceScenario.Workflow}");

        // Act
        var page = Render<WorkflowTrace>();

        // Assert
        page.WaitForAssertion(() => page.Find("section[aria-labelledby='workflow-saga-heading'] [role='status']").TextContent
            .ShouldBe("No Gallery placement uses this workflow ID."));
        page.Find("section[aria-labelledby='workflow-timeline-heading'] [role='alert']").TextContent.ShouldContain("Admin outbox", StringComparison.Ordinal);
        page.Find("section[aria-labelledby='workflow-candidates-heading'] [role='status']").TextContent
            .ShouldBe("No candidate signals for this workflow.");
        page.Find("section[aria-labelledby='workflow-timeline-heading'] p[role='status']").TextContent
            .ShouldBe("No retained events for this workflow.");
    }

    [Theory]
    [InlineData("not-a-workflow")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task An_invalid_workflow_is_explained_without_a_request(string workflow)
    {
        // Arrange
        using var scenario = new WorkflowTraceScenario(this);
        var page = Render<WorkflowTrace>();

        // Act
        await page.Find("#workflow-trace-id").ChangeAsync(new ChangeEventArgs { Value = workflow });
        await page.Find("form").SubmitAsync();

        // Assert
        page.Find("[role='alert']").TextContent.ShouldContain("workflow ID", StringComparison.Ordinal);
        scenario.Paths.ShouldBeEmpty();
    }
}
