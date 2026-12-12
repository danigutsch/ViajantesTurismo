using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

[TestScope(TestScope.Component)]
public sealed class DispositionHistoryLifetimeTests : BunitContext
{
    [Fact]
    public async Task Leaving_the_page_cancels_a_replay_that_is_still_in_flight()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var api = new GatedDispositionHistoryApiClient();
        Services.AddSingleton<IDispositionHistoryApiClient>(api);
        var page = Render<DispositionHistory>();
        var replay = page.Replay(DispositionHistoryPageDriver.Point);
        var replayToken = await api.ReplayStarted.WaitAsync(ct);
        var progress = page.Find("section[aria-label='Replay after a restore'] [role='status']").TextContent;
        var buttonsDisabled = page.FindAll("button[type='button']").Count(button => button.HasAttribute("disabled"));
        var cancelledWhileOpen = replayToken.IsCancellationRequested;

        // Act
        await DisposeComponentsAsync();
        await replay.WaitAsync(ct);

        // Assert
        progress.ShouldContain("Sending the export", StringComparison.Ordinal);
        buttonsDisabled.ShouldBe(2);
        cancelledWhileOpen.ShouldBeFalse();
        replayToken.IsCancellationRequested.ShouldBeTrue();
    }
}
