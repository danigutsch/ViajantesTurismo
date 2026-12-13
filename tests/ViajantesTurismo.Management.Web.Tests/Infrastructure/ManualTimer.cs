namespace ViajantesTurismo.Management.Web.Tests.Infrastructure;

/// <summary>
/// A timer owned by <see cref="ManualTimeProvider"/> that fires only when that clock is advanced past its due time.
/// </summary>
internal sealed class ManualTimer(ManualTimeProvider clock, TimerCallback callback, object? state) : ITimer
{
    /// <summary>Gets or sets when the timer fires next, or <see langword="null"/> when it is not scheduled.</summary>
    internal DateTimeOffset? DueAt
    {
        get; set;
    }

    /// <summary>Gets or sets the interval between repeated firings, or an infinite span for a one-shot timer.</summary>
    internal TimeSpan Period
    {
        get; set;
    } = Timeout.InfiniteTimeSpan;

    /// <inheritdoc />
    public bool Change(TimeSpan dueTime, TimeSpan period)
    {
        clock.Schedule(this, dueTime, period);
        return true;
    }

    /// <inheritdoc />
    public void Dispose() => clock.Remove(this);

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }

    /// <summary>Runs the timer callback with its state.</summary>
    internal void Fire() => callback(state);
}
