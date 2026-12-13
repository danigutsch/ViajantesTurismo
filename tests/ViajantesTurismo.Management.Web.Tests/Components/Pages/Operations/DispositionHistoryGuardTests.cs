using Microsoft.AspNetCore.Components;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class DispositionHistoryGuardTests : BunitContext
{
    private readonly ScriptedDispositionHistoryApiClient _api = new();

    public DispositionHistoryGuardTests()
    {
        Services.AddSingleton<IDispositionHistoryApiClient>(_api);
    }

    [Fact]
    public async Task A_second_watermark_or_a_replay_requested_while_a_watermark_is_being_recorded_is_ignored()
    {
        // Arrange
        var testCancellation = Xunit.TestContext.Current.CancellationToken;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _api.Watermark = async ct =>
        {
            started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            throw new InvalidOperationException("The gated watermark only ends by cancellation.");
        };
        var page = Render<DispositionHistory>();
        var record = page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Record watermark");
        var replay = page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Confirm replay");
        await page.Find("#disposition-replay-point").InputAsync(new ChangeEventArgs { Value = DispositionHistoryPageDriver.Point });
        page.SelectFile(DispositionHistoryScenario.File);
        var recording = page.RecordWatermark(DispositionHistoryPageDriver.Point);
        await started.Task.WaitAsync(testCancellation);

        // Act
        await record.ClickAsync();
        await replay.ClickAsync();
        await DisposeComponentsAsync();
        await recording.WaitAsync(testCancellation);

        // Assert
        _api.WatermarkRequests.ShouldBe(1);
        _api.ReplayRequests.ShouldBe(0);
    }

    [Fact]
    public async Task A_file_that_cannot_be_read_during_the_replay_asks_for_it_to_be_selected_again()
    {
        // Arrange
        _api.ReplayAnswer = _ => throw new IOException("synthetic-private-read-failure");
        var page = Render<DispositionHistory>();

        // Act
        await page.Replay(DispositionHistoryPageDriver.Point);

        // Assert
        var replaySection = page.Find("section[aria-label='Replay after a restore']");
        replaySection.QuerySelector("[role='alert']").ShouldNotBeNull().TextContent.ShouldBe("The file could not be read. Select it again and confirm the replay.");
        page.Markup.ShouldNotContain("synthetic-private-read-failure", StringComparison.Ordinal);
        page.FindAll("button[type='button']").Count(button => button.HasAttribute("disabled")).ShouldBe(0);
    }

    [Fact]
    public async Task A_replay_that_changed_nothing_shows_no_kind_table_and_says_no_lineage_needs_regeneration()
    {
        // Arrange
        _api.ReplayAnswer = _ => Task.FromResult(HttpOutcomeMapper.Succeeded(System.Net.HttpStatusCode.OK, new GetDocumentDispositionReplayDto
        {
            CompleteThrough = new DateTimeOffset(2026, 11, 30, 9, 0, 0, TimeSpan.Zero),
            Applied = 0,
            AlreadyApplied = 4,
            AlreadyPresent = 9,
            RegenerationRequired = 0,
            Kinds = [],
            RegenerationLineageIds = [],
        }));
        var page = Render<DispositionHistory>();

        // Act
        await page.Replay(DispositionHistoryPageDriver.Point);

        // Assert
        page.Markup.ShouldContain("No lineage needs regeneration.", StringComparison.Ordinal);
        page.FindAll("table").ShouldBeEmpty();
        page.Markup.ShouldNotContain("Lineages to regenerate", StringComparison.Ordinal);
        page.Markup.ShouldContain("Replay complete. Review the summary below.", StringComparison.Ordinal);
    }
}
