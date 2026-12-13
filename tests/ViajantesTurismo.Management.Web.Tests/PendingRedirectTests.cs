using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Helpers;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests;

[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Unit)]
public sealed class PendingRedirectTests
{
    [Fact]
    public async Task The_page_may_redirect_when_the_announced_delay_is_over()
    {
        // Arrange
        var clock = new ManualTimeProvider();
        await using var redirect = new PendingRedirect();
        var waiting = redirect.Wait(clock);
        clock.Advance(PendingRedirect.Delay - TimeSpan.FromMilliseconds(1));
        var endedEarly = waiting.IsCompleted;

        // Act
        clock.Advance(TimeSpan.FromMilliseconds(1));
        var mayRedirect = await waiting;

        // Assert
        endedEarly.ShouldBeFalse();
        mayRedirect.ShouldBeTrue();
        redirect.IsPending.ShouldBeTrue();
        redirect.IsCancelled.ShouldBeFalse();
    }

    [Fact]
    public async Task Staff_who_cancel_stay_on_the_page()
    {
        // Arrange
        var clock = new ManualTimeProvider();
        await using var redirect = new PendingRedirect();
        var waiting = redirect.Wait(clock);

        // Act
        await redirect.Cancel();
        var mayRedirect = await waiting;

        // Assert
        mayRedirect.ShouldBeFalse();
        redirect.IsPending.ShouldBeFalse();
        redirect.IsCancelled.ShouldBeTrue();
        clock.ScheduledTimerCount.ShouldBe(0);
    }

    [Fact]
    public async Task A_new_save_forgets_the_cancelled_redirect()
    {
        // Arrange
        await using var redirect = new PendingRedirect();
        await redirect.Cancel();

        // Act
        redirect.Reset();

        // Assert
        redirect.IsCancelled.ShouldBeFalse();
        redirect.IsPending.ShouldBeFalse();
    }

    [Fact]
    public async Task Closing_the_page_ends_the_wait()
    {
        // Arrange
        var clock = new ManualTimeProvider();
        var redirect = new PendingRedirect();
        var waiting = redirect.Wait(clock);

        // Act
        await redirect.DisposeAsync();
        var mayRedirect = await waiting;

        // Assert
        mayRedirect.ShouldBeFalse();
        clock.ScheduledTimerCount.ShouldBe(0);
    }

    [Fact]
    public async Task A_closed_page_does_not_start_a_redirect()
    {
        // Arrange
        var clock = new ManualTimeProvider();
        var redirect = new PendingRedirect();
        await redirect.DisposeAsync();

        // Act
        var mayRedirect = await redirect.Wait(clock);

        // Assert
        mayRedirect.ShouldBeFalse();
        clock.ScheduledTimerCount.ShouldBe(0);
    }
}
