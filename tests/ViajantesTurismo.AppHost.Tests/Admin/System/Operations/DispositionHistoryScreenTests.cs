using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Playwright;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.Bases;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.Fixtures;

namespace ViajantesTurismo.AppHost.Tests.Admin.System.Operations;

/// <summary>
/// Runs the disposition history operations as one Admin in the browser against the real Admin API, which signs the export
/// with the key the AppHost generates for the run.
/// </summary>
[TestHost(TestHost.Aspire)]
[Trait(TestTraitNames.SurfaceName, TestTraits.AdminSurface)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
[TestScope(TestScope.System)]
public sealed class DispositionHistoryScreenTests(AspireSystemTestFixture fixture)
    : AspireSystemTestBase<AspireSystemTestFixture>(fixture)
{
    [Fact]
    public async Task Admin_records_a_watermark_downloads_the_signed_export_and_sends_it_to_the_replay_on_the_same_page()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var settled = TimeProvider.System.GetUtcNow().AddMinutes(-20);
        var point = new DateTimeOffset(settled.Year, settled.Month, settled.Day, settled.Hour, settled.Minute, settled.Second, TimeSpan.Zero);
        var typedPoint = point.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        var shownPoint = point.ToString("u", CultureInfo.InvariantCulture);
        List<string> policyViolations = [];
        Page.Console += (_, message) =>
        {
            if (message.Text.Contains("Content Security Policy", StringComparison.OrdinalIgnoreCase))
            {
                policyViolations.Add(message.Text);
            }
        };
        await NavigateTo("/operations/disposition-history");
        var watermark = Page.GetByRole(AriaRole.Region, new PageGetByRoleOptions { Name = "Record a watermark" });
        var export = Page.GetByRole(AriaRole.Region, new PageGetByRoleOptions { Name = "Export the history" });
        var replay = Page.GetByRole(AriaRole.Region, new PageGetByRoleOptions { Name = "Replay after a restore" });
        var summary = Page.GetByRole(AriaRole.Region, new PageGetByRoleOptions { Name = "Replay summary" });

        // Act
        await watermark.GetByLabel("Complete through (UTC)").FillAsync(typedPoint);
        await watermark.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Record watermark" }).ClickAsync();

        // Assert
        await Expect(watermark.GetByRole(AriaRole.Status)).ToHaveTextAsync($"Watermark recorded. The history is complete through {shownPoint}.");

        // Act
        var download = await Page.RunAndWaitForDownloadAsync(
            () => export.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Download export" }).ClickAsync());
        var downloadFailure = await download.FailureAsync();
        byte[] file;
        await using (var downloaded = await download.CreateReadStreamAsync())
        using (var buffer = new MemoryStream())
        {
            await downloaded.CopyToAsync(buffer, ct);
            file = buffer.ToArray();
        }

        using var exported = JsonDocument.Parse(file);
        var entryCount = exported.RootElement.GetProperty("entryCount").GetInt32();
        var entryCountMember = string.Create(CultureInfo.InvariantCulture, $"\"entryCount\":{entryCount}");
        var original = Encoding.UTF8.GetString(file);
        var tampered = original.Replace(entryCountMember, string.Create(CultureInfo.InvariantCulture, $"\"entryCount\":{entryCount + 1}"), StringComparison.Ordinal);
        var keyId = exported.RootElement.GetProperty("keyId").GetString();
        var authenticationTag = exported.RootElement.GetProperty("authenticationTag").GetString();
        var isSigned = !string.IsNullOrWhiteSpace(keyId) && !string.IsNullOrWhiteSpace(authenticationTag);

        // Assert
        downloadFailure.ShouldBeNull();
        download.SuggestedFilename.ShouldBe($"document-disposition-history-{point:yyyyMMdd'T'HHmmss'Z'}.json");
        exported.RootElement.GetProperty("formatVersion").GetInt32().ShouldBe(3);
        isSigned.ShouldBeTrue();
        tampered.ShouldNotBe(original);
        exported.RootElement.GetProperty("watermark").GetProperty("completeThrough").GetDateTimeOffset().ShouldBe(point);
        await Expect(Page).ToHaveURLAsync(new Uri(Fixture.WebAppUrl, "/operations/disposition-history").ToString());

        // Act
        await replay.GetByLabel("Backup point (UTC)").FillAsync(typedPoint);
        await replay.GetByLabel("Export file").SetInputFilesAsync(new FilePayload
        {
            Name = download.SuggestedFilename,
            MimeType = "application/json",
            Buffer = file,
        });
        await replay.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Confirm replay" }).ClickAsync();

        // Assert
        // WHY: the Admin API verified the signature of the uploaded bytes and answered. A replay is meant for a restored database
        // that records nothing new: on a stack where nothing was recorded after the watermark it completes, and while other
        // tests record dispositions on this stack the API refuses it, as the restore runbook states. Either answer is given
        // to a file that arrived intact; the summary itself is covered by the component tests.
        var completed = replay.GetByRole(AriaRole.Status).Filter(new LocatorFilterOptions { HasText = "Replay complete. Review the summary below." });
        var refusedAsBusy = replay.GetByRole(AriaRole.Alert).Filter(new LocatorFilterOptions { HasText = "lacks history recorded here after the restore" });
        await Expect(completed.Or(refusedAsBusy)).ToBeVisibleAsync();
        if (await completed.IsVisibleAsync())
        {
            await Expect(summary.Locator("dt:text-is('History complete through') + dd")).ToHaveTextAsync(shownPoint);
            await Expect(summary.Locator("dt:text-is('Changes applied') + dd")).ToHaveTextAsync("0");
            await Expect(summary.Locator("dt:text-is('Entries the restore already held') + dd"))
                .ToHaveTextAsync(entryCount.ToString(CultureInfo.InvariantCulture));
            await Expect(summary.GetByText("No lineage needs regeneration.")).ToBeVisibleAsync();
        }

        // Act
        await replay.GetByLabel("Export file").SetInputFilesAsync(new FilePayload
        {
            Name = download.SuggestedFilename,
            MimeType = "application/json",
            Buffer = Encoding.UTF8.GetBytes(tampered),
        });
        await replay.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Confirm replay" }).ClickAsync();

        // Assert
        await Expect(replay.GetByRole(AriaRole.Alert)).ToContainTextAsync("Send the unmodified export this application produced");
        await Expect(summary).ToHaveCountAsync(0);
        policyViolations.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_start_that_is_not_a_UTC_instant_returns_to_the_page_with_what_to_do()
    {
        // Arrange
        await NavigateTo("/operations/disposition-history");
        var export = Page.GetByRole(AriaRole.Region, new PageGetByRoleOptions { Name = "Export the history" });

        // Act
        await export.GetByLabel("Start (UTC, optional)").FillAsync("yesterday");
        await export.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Download export" }).ClickAsync();

        // Assert
        await Expect(Page).ToHaveURLAsync(new Uri(Fixture.WebAppUrl, "/operations/disposition-history?export=invalid-since").ToString());
        await Expect(export.GetByRole(AriaRole.Alert)).ToContainTextAsync("leave it empty to export the whole history");
    }
}
