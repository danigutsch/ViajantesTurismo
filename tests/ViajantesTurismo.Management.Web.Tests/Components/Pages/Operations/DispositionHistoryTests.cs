using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;
using ContractConstants = ViajantesTurismo.Admin.Contracts.Application.ContractConstants;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

[TestScope(TestScope.Component)]
public sealed class DispositionHistoryTests : BunitContext
{
    [Fact]
    public void Disposition_history_requires_only_the_admin_role()
    {
        // Arrange
        var type = typeof(DispositionHistory);

        // Act
        var policy = type.GetCustomAttributes(typeof(AuthorizeAttribute), false).OfType<AuthorizeAttribute>().ShouldHaveSingleItem();

        // Assert
        policy.Roles.ShouldBe("Admin");
    }

    [Fact]
    public void The_page_offers_the_three_operations_with_labelled_fields_and_calls_nothing_on_its_own()
    {
        // Arrange
        using var scenario = new DispositionHistoryScenario(this);

        // Act
        var page = Render<DispositionHistory>();

        // Assert
        page.Find("h1").TextContent.ShouldBe("Disposition history");
        page.Find("section[aria-label='Record a watermark'] label[for='disposition-watermark-point']").TextContent.ShouldContain("UTC", StringComparison.Ordinal);
        page.Find("section[aria-label='Replay after a restore'] label[for='disposition-replay-point']").TextContent.ShouldContain("Backup point", StringComparison.Ordinal);
        page.Find("label[for='disposition-replay-file']").TextContent.ShouldContain("Export file", StringComparison.Ordinal);
        var picker = page.Find("input#disposition-replay-file");
        picker.GetAttribute("type").ShouldBe("file");
        picker.GetAttribute("accept").ShouldBe(".json,application/json");
        page.FindAll("section[aria-label='Replay summary']").ShouldBeEmpty();
        page.FindAll("[role='alert']").ShouldBeEmpty();
        scenario.Requests.ShouldBeEmpty();
    }

    [Fact]
    public void The_export_is_a_plain_antiforgery_protected_form_post_that_downloads_without_script()
    {
        // Arrange
        using var scenario = new DispositionHistoryScenario(this);

        // Act
        var page = Render<DispositionHistory>();

        // Assert
        var form = page.Find("section[aria-label='Export the history'] form");
        form.GetAttribute("method").ShouldBe("post");
        form.GetAttribute("action").ShouldBe("/operations/disposition-history/export");
        form.HasAttribute("data-enhance").ShouldBeFalse();
        page.FindComponent<AntiforgeryToken>().ShouldNotBeNull();
        var since = form.QuerySelector("input#disposition-export-since").ShouldNotBeNull();
        since.GetAttribute("name").ShouldBe("since");
        since.HasAttribute("required").ShouldBeFalse();
        form.QuerySelector("label[for='disposition-export-since']").ShouldNotBeNull();
        form.QuerySelector("button[type='submit']").ShouldNotBeNull().TextContent.Trim().ShouldBe("Download export");
    }

    [Fact]
    public async Task An_admin_records_a_watermark_for_a_UTC_point()
    {
        // Arrange
        using var scenario = new DispositionHistoryScenario(this);
        var page = Render<DispositionHistory>();

        // Act
        await page.RecordWatermark($"  {DispositionHistoryPageDriver.Point}  ");

        // Assert
        var request = scenario.Requests.ShouldHaveSingleItem();
        request.PathAndQuery.ShouldBe("/api/v1/operations/disposition-history/watermarks");
        using var body = JsonDocument.Parse(request.Body.ShouldNotBeNull());
        body.RootElement.GetProperty("completeThrough").GetDateTimeOffset().ShouldBe(new DateTimeOffset(2026, 11, 30, 9, 0, 0, TimeSpan.Zero));
        page.Find("[role='status']").TextContent.ShouldBe("Watermark recorded. The history is complete through 2026-11-30 09:00:00Z.");
        page.FindAll("[role='alert']").ShouldBeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("yesterday")]
    [InlineData("2026-11-30 09:00")]
    [InlineData("2026-11-30T09:00:00-03:00")]
    [InlineData("11/30/2026")]
    public async Task A_point_that_is_not_a_UTC_instant_is_not_sent(string point)
    {
        // Arrange
        using var scenario = new DispositionHistoryScenario(this);
        var page = Render<DispositionHistory>();

        // Act
        await page.RecordWatermark(point);
        await page.Replay(point);

        // Assert
        scenario.Requests.ShouldBeEmpty();
        var alerts = page.FindAll("[role='alert']").Select(alert => alert.TextContent).ToArray();
        alerts.Length.ShouldBe(2);
        var showExample = alerts.Count(alert => alert.Contains("2026-11-30T09:00:00Z", StringComparison.Ordinal));
        showExample.ShouldBe(2);
    }

    [Fact]
    public async Task An_admin_replays_an_export_and_reads_the_summary_with_the_lineages_to_regenerate()
    {
        // Arrange
        using var scenario = new DispositionHistoryScenario(this);
        var page = Render<DispositionHistory>();

        // Act
        await page.Replay(DispositionHistoryPageDriver.Point);

        // Assert
        var request = scenario.Requests.ShouldHaveSingleItem();
        request.PathAndQuery.ShouldBe("/api/v1/operations/disposition-history/replay?backupPoint=2026-11-30T09%3A00%3A00.0000000%2B00%3A00");
        request.Message.Content.ShouldNotBeNull().Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/json");
        request.Body.ShouldBe(DispositionHistoryScenario.File);
        page.Find("[role='status']").TextContent.ShouldContain("Replay complete", StringComparison.Ordinal);
        var summary = page.Find("section[aria-label='Replay summary']");
        var totals = summary.QuerySelectorAll("dl dd").Select(value => value.TextContent.Trim()).ToArray();
        totals.ShouldBe(["2026-11-30 09:00:00Z", "3", "2", "7", "1"]);
        var kinds = summary.QuerySelectorAll("table tbody tr")
            .Select(row => string.Join('|', row.Children.Select(cell => cell.TextContent.Trim())))
            .ToArray();
        kinds.ShouldBe(["Finalized|1|0|1", "Purged|2|2|0"]);
        summary.QuerySelector("table caption").ShouldNotBeNull();
        summary.QuerySelectorAll("ul li code").ShouldHaveSingleItem().TextContent.ShouldBe(DispositionHistoryScenario.Lineage);
        summary.TextContent.ShouldContain("Regenerate", StringComparison.Ordinal);
        page.Markup.ShouldNotContain(DispositionHistoryScenario.FileMarker, StringComparison.Ordinal);
        page.Markup.ShouldNotContain("export.json", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_replay_needs_a_selected_file()
    {
        // Arrange
        using var scenario = new DispositionHistoryScenario(this);
        var page = Render<DispositionHistory>();
        await page.Find("#disposition-replay-point").InputAsync(new ChangeEventArgs { Value = DispositionHistoryPageDriver.Point });

        // Act
        await page.Click("Confirm replay");

        // Assert
        scenario.Requests.ShouldBeEmpty();
        page.Find("[role='alert']").TextContent.ShouldBe("Select the export file to replay.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task An_empty_or_oversized_file_is_refused_before_it_is_read(int bytesOverLimit)
    {
        // Arrange
        using var scenario = new DispositionHistoryScenario(this);
        var page = Render<DispositionHistory>();
        var size = bytesOverLimit == 0 ? 0 : ContractConstants.DispositionHistoryExportMaxFileBytes + bytesOverLimit;
        var file = InputFileContent.CreateFromBinary(new byte[size], "export.json");
        await page.Find("#disposition-replay-point").InputAsync(new ChangeEventArgs { Value = DispositionHistoryPageDriver.Point });

        // Act
        page.FindComponent<InputFile>().UploadFiles(file);
        await page.Click("Confirm replay");

        // Assert
        scenario.Requests.ShouldBeEmpty();
        page.Find("[role='alert']").TextContent.ShouldBe("Select an export file that is not empty and no larger than 8 MiB.");
    }

    [Fact]
    public async Task A_file_of_exactly_the_limit_is_sent()
    {
        // Arrange
        using var scenario = new DispositionHistoryScenario(this);
        var page = Render<DispositionHistory>();
        var file = InputFileContent.CreateFromBinary(new byte[ContractConstants.DispositionHistoryExportMaxFileBytes], "export.json");
        await page.Find("#disposition-replay-point").InputAsync(new ChangeEventArgs { Value = DispositionHistoryPageDriver.Point });

        // Act
        page.FindComponent<InputFile>().UploadFiles(file);
        await page.Click("Confirm replay");

        // Assert
        scenario.Requests.ShouldHaveSingleItem().Body.ShouldNotBeNull().Length.ShouldBe((int)ContractConstants.DispositionHistoryExportMaxFileBytes);
        page.FindAll("[role='alert']").ShouldBeEmpty();
    }

    [Theory]
    [InlineData("invalid-since", "leave it empty to export the whole history")]
    [InlineData("refused-since", "leave it empty to export the whole history")]
    [InlineData("conflict", "Record a watermark")]
    [InlineData("denied", "unavailable for this session")]
    [InlineData("busy", "Wait a minute")]
    [InlineData("unavailable", "could not be produced")]
    [InlineData("anything-else", "could not be produced")]
    public void A_refused_export_returns_to_the_page_with_what_to_do(string code, string expected)
    {
        // Arrange
        using var scenario = new DispositionHistoryScenario(this);
        this.GetNavigationManager().NavigateTo($"operations/disposition-history?export={code}");

        // Act
        var page = Render<DispositionHistory>();

        // Assert
        var alert = page.Find("section[aria-label='Export the history'] [role='alert']").TextContent;
        alert.ShouldContain(expected, StringComparison.Ordinal);
        alert.ShouldNotContain(code, StringComparison.Ordinal);
        scenario.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task Requesting_a_new_export_replaces_the_previous_refusal_with_a_status()
    {
        // Arrange
        using var scenario = new DispositionHistoryScenario(this);
        this.GetNavigationManager().NavigateTo("operations/disposition-history?export=conflict");
        var page = Render<DispositionHistory>();

        // Act
        await page.Click("Download export");

        // Assert
        var export = page.Find("section[aria-label='Export the history']");
        export.QuerySelectorAll("[role='alert']").ShouldBeEmpty();
        export.QuerySelector("[role='status']").ShouldNotBeNull().TextContent.ShouldContain("download starts", StringComparison.Ordinal);
    }
}
