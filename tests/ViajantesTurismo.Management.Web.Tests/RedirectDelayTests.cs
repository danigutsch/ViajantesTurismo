using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Helpers;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests;

[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Unit)]
public sealed class RedirectDelayTests
{
    private static readonly TimeSpan Delay = TimeSpan.FromSeconds(3);

    [Fact]
    public async Task Elapsed_reports_true_when_the_clock_reaches_the_delay_without_cancellation()
    {
        // Arrange
        var clock = new ManualTimeProvider();
        using var source = new CancellationTokenSource();
        var waiting = RedirectDelay.Elapsed(Delay, clock, source.Token);

        // Act
        clock.Advance(Delay);
        var elapsed = await waiting.WaitAsync(TimeSpan.FromSeconds(1), Xunit.TestContext.Current.CancellationToken);

        // Assert
        elapsed.ShouldBeTrue();
    }

    [Fact]
    public void Elapsed_keeps_waiting_until_the_clock_reaches_the_delay()
    {
        // Arrange
        var clock = new ManualTimeProvider();
        using var source = new CancellationTokenSource();
        var waiting = RedirectDelay.Elapsed(Delay, clock, source.Token);

        // Act
        clock.Advance(Delay - TimeSpan.FromMilliseconds(1));

        // Assert
        waiting.IsCompleted.ShouldBeFalse();
    }

    [Fact]
    public async Task Elapsed_reports_false_when_the_user_canceled_before_the_wait()
    {
        // Arrange
        var clock = new ManualTimeProvider();
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        // Act
        var elapsed = await RedirectDelay.Elapsed(Delay, clock, source.Token);

        // Assert
        elapsed.ShouldBeFalse();
    }

    [Fact]
    public async Task Elapsed_reports_false_when_the_user_cancels_during_the_wait()
    {
        // Arrange
        var clock = new ManualTimeProvider();
        using var source = new CancellationTokenSource();
        var waiting = RedirectDelay.Elapsed(Delay, clock, source.Token);

        // Act
        await source.CancelAsync();
        var elapsed = await waiting;

        // Assert
        elapsed.ShouldBeFalse();
        clock.ScheduledTimerCount.ShouldBe(0);
    }
}
