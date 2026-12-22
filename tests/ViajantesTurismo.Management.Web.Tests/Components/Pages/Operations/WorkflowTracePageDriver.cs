using Microsoft.AspNetCore.Components;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>Drives the workflow trace page and reads what it found.</summary>
internal static class WorkflowTracePageDriver
{
    /// <summary>Enters a workflow ID and traces it.</summary>
    public static async Task Trace(this IRenderedComponent<WorkflowTrace> page, string workflow)
    {
        await page.Find("#workflow-trace-id").ChangeAsync(new ChangeEventArgs { Value = workflow });
        await page.Find("form").SubmitAsync();
    }

    /// <summary>Reads the candidate signals listed for the workflow.</summary>
    public static string[] Candidates(this IRenderedComponent<WorkflowTrace> page) =>
        [.. page.FindAll("section[aria-labelledby='workflow-candidates-heading'] li").Select(item => item.TextContent)];

    /// <summary>Reads the rows of the merged timeline.</summary>
    public static string[] TimelineRows(this IRenderedComponent<WorkflowTrace> page) =>
        [.. page.FindAll("tbody tr").Select(row => row.TextContent)];
}
