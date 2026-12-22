using Microsoft.AspNetCore.Components;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>Drives the forms of the disposition history page in component tests.</summary>
internal static class DispositionHistoryPageDriver
{
    /// <summary>A backup or completeness point every scenario accepts.</summary>
    public const string Point = "2026-11-30T09:00:00Z";

    /// <summary>Enters a completeness point and records the watermark.</summary>
    public static async Task RecordWatermark(this IRenderedComponent<DispositionHistory> page, string point)
    {
        await page.Find("#disposition-watermark-point").InputAsync(new ChangeEventArgs { Value = point });
        await page.Click("Record watermark");
    }

    /// <summary>Enters the backup point of the replay form.</summary>
    public static async Task EnterReplayPoint(this IRenderedComponent<DispositionHistory> page, string point) =>
        await page.Find("#disposition-replay-point").InputAsync(new ChangeEventArgs { Value = point });

    /// <summary>Selects the given file in the replay form.</summary>
    public static void SelectFile(this IRenderedComponent<DispositionHistory> page, InputFileContent file) =>
        page.FindComponent<InputFile>().UploadFiles(file);

    /// <summary>Selects an export file with the given content.</summary>
    public static void SelectFile(this IRenderedComponent<DispositionHistory> page, string content) =>
        page.SelectFile(InputFileContent.CreateFromText(content, "export.json", contentType: "application/json"));

    /// <summary>Enters a backup point, selects the scenario file and confirms the replay.</summary>
    public static async Task Replay(this IRenderedComponent<DispositionHistory> page, string point)
    {
        await page.EnterReplayPoint(point);
        page.SelectFile(DispositionHistoryScenario.File);
        await page.Click("Confirm replay");
    }

    /// <summary>Clicks the one button with the given text.</summary>
    public static async Task Click(this IRenderedComponent<DispositionHistory> page, string text) =>
        await page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == text).ClickAsync();
}
